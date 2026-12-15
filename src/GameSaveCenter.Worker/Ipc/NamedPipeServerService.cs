using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using GameSaveCenter.Contracts;
using GameSaveCenter.Worker.Configuration;
using GameSaveCenter.Worker.Persistence;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GameSaveCenter.Worker.Ipc;

/// <summary>Current-user-only newline-delimited JSON named-pipe server.</summary>
public sealed class NamedPipeServerService : BackgroundService
{
    private const int MaximumConcurrentClients = 32;
    private readonly IpcRequestDispatcher _dispatcher;
    private readonly SqliteStateStore _store;
    private readonly WorkerOptions _options;
    private readonly ILogger<NamedPipeServerService> _logger;
    private readonly IpcReadCancellationRegistry _readCancellations;
    private readonly JsonSerializerOptions _json=new(JsonSerializerDefaults.Web){PropertyNameCaseInsensitive=true};
    private readonly SemaphoreSlim clientSlots = new(MaximumConcurrentClients, MaximumConcurrentClients);

    public NamedPipeServerService(IpcRequestDispatcher dispatcher, SqliteStateStore store, WorkerOptions options, ILogger<NamedPipeServerService> logger, IpcReadCancellationRegistry? readCancellations = null)
    { _dispatcher=dispatcher;_store=store;_options=options;_logger=logger;_readCancellations=readCancellations ?? new IpcReadCancellationRegistry(); }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var maintenanceCancellation = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        var maintenanceTask = MaintainLedgerAsync(maintenanceCancellation.Token);
        try
        {
            while(!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var pipe=new NamedPipeServerStream(_options.PipeName,PipeDirection.InOut,NamedPipeServerStream.MaxAllowedServerInstances,
                        PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly,64*1024,64*1024);
                    await pipe.WaitForConnectionAsync(stoppingToken).ConfigureAwait(false);
                    _=HandleClientAsync(pipe,stoppingToken);
                }
                catch(OperationCanceledException) when(stoppingToken.IsCancellationRequested){break;}
                catch(Exception ex){_logger.LogError(ex,"Named pipe accept failed");await Task.Delay(1000,stoppingToken).ConfigureAwait(false);}
            }
        }
        finally
        {
            maintenanceCancellation.Cancel();
            try { await maintenanceTask.ConfigureAwait(false); }
            catch (OperationCanceledException) when (maintenanceCancellation.IsCancellationRequested) { }
        }
    }

    private async Task MaintainLedgerAsync(CancellationToken token)
    {
        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
            while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
            {
                try { await _store.MaintainIpcRequestLedgerAsync(token).ConfigureAwait(false); }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { return; }
                catch (Exception ex) { _logger.LogWarning(ex, "IPC request ledger maintenance failed"); }
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    private async Task HandleClientAsync(NamedPipeServerStream pipe,CancellationToken token)
    {
        if (!clientSlots.Wait(0))
        {
            _logger.LogWarning("Named pipe client limit reached; closing the excess client connection");
            await pipe.DisposeAsync().ConfigureAwait(false);
            return;
        }

        try
        {
            await HandleClientCoreAsync(pipe, token).ConfigureAwait(false);
        }
        finally
        {
            clientSlots.Release();
        }
    }

    private async Task HandleClientCoreAsync(NamedPipeServerStream pipe,CancellationToken token)
    {
        await using (pipe)
        {
            using var reader=new StreamReader(pipe,new UTF8Encoding(false),false,64*1024,true);
            var lineReader = new BoundedIpcLineReader(reader);
            await using var writer=new StreamWriter(pipe,new UTF8Encoding(false),64*1024,true){AutoFlush=true};
            try
            {
                while(pipe.IsConnected&&!token.IsCancellationRequested)
                {
                    var message = await lineReader.ReadAsync(token).ConfigureAwait(false);
                    if (message.IsTooLarge)
                    {
                        await WriteErrorAsync(writer, "MESSAGE_TOO_LARGE", "IPC message exceeded the configured limit.").ConfigureAwait(false);
                        continue;
                    }
                    if (message.Line == null) break;
                    var line = message.Line;
                    IpcEnvelope? request;
                    try{request=JsonSerializer.Deserialize<IpcEnvelope>(line,_json);}catch(JsonException ex)
                    {
                        await WriteErrorAsync(writer, "INVALID_JSON", ex.Message).ConfigureAwait(false);continue;
                    }
                    if(request==null)continue;
                    var response=await DispatchClientRequestAsync(request,token).ConfigureAwait(false);
                    await WriteEnvelopeAsync(writer, response).ConfigureAwait(false);
                }
            }
            catch(IOException){/* Client closed while a response was in flight. */}
            catch(OperationCanceledException) when(token.IsCancellationRequested){ }
            catch(OperationCanceledException){_logger.LogDebug("Safe IPC read stopped after caller cancellation.");}
            catch(Exception ex){_logger.LogWarning(ex,"Named pipe client failed");}
        }
    }

    internal async Task<IpcEnvelope> DispatchClientRequestAsync(IpcEnvelope request, CancellationToken token)
    {
        if (!TryGetCancelableHistoryQuery(request, out var query))
            return await DispatchWithReplayProtectionAsync(request, token).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(request.RequestId))
            return Error(request, "REQUEST_ID_REQUIRED", "可取消的历史读取必须提供 RequestId。");

        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        if (!_readCancellations.TryRegister(request.RequestId, cancellation))
            return Error(request, "REQUEST_ID_CONFLICT", "相同 RequestId 的历史读取仍在执行。");
        try
        {
            return await DispatchWithReplayProtectionAsync(request, cancellation.Token).ConfigureAwait(false);
        }
        finally
        {
            _readCancellations.Remove(request.RequestId, cancellation);
        }
    }

    private bool TryGetCancelableHistoryQuery(IpcEnvelope request, out BackupHistoryPageQueryDto query)
    {
        query = null!;
        if (!string.Equals(request.Type, MessageTypes.ListBackupHistoryPage, StringComparison.Ordinal)) return false;
        try
        {
            var parsed = JsonSerializer.Deserialize<BackupHistoryPageQueryDto>(request.PayloadJson, _json);
            if (parsed == null || !IpcRequestSemantics.CanCancelWhenClientStopsWaiting(request.Type, parsed)) return false;
            query = parsed;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private async Task<IpcEnvelope> DispatchWithReplayProtectionAsync(IpcEnvelope request, CancellationToken token)
    {
        if (!IpcRequestPolicy.RequiresReplayProtection(request.Type))
            return await _dispatcher.DispatchAsync(request,token).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(request.RequestId))
            return Error(request, "REQUEST_ID_REQUIRED", "该写请求必须提供 RequestId，未执行操作。");

        var claim=await _store.ClaimIpcRequestAsync(request.RequestId,request.Type,request.ProtocolVersion,request.PayloadJson,token).ConfigureAwait(false);
        if (claim.IsConflict)
        {
            _logger.LogWarning("IPC RequestId conflict rejected. RequestId={RequestId} Type={Type}", request.RequestId, request.Type);
            return Error(request, "REQUEST_ID_CONFLICT", "该 RequestId 已用于不同的请求内容，请使用新的 RequestId。");
        }
        if (!claim.IsOwner)
        {
            if (claim.State==IpcRequestState.Completed && !string.IsNullOrWhiteSpace(claim.ResponseJson))
            {
                try
                {
                    var replay=JsonSerializer.Deserialize<IpcEnvelope>(claim.ResponseJson,_json);
                    if (replay!=null)return replay;
                }
                catch(JsonException ex)
                {
                    _logger.LogError(ex,"Stored IPC response could not be replayed. RequestId={RequestId}",request.RequestId);
                }
                return Error(request,"REQUEST_RESPONSE_CORRUPT","已提交请求的结果记录损坏，请在任务中心核对实际状态。");
            }

            var code=claim.State==IpcRequestState.Interrupted?"REQUEST_INTERRUPTED":"REQUEST_IN_PROGRESS";
            var message=claim.State==IpcRequestState.Interrupted
                ?"此前 Worker 已退出，未重放该写请求；请先在任务中心核对状态。"
                :"相同请求仍在 Worker 中执行，未重复提交；请稍后查询任务状态。";
            return Error(request,code,message);
        }

        var response=await _dispatcher.DispatchAsync(request,token).ConfigureAwait(false);
        var serialized=JsonSerializer.Serialize(response,_json);
        await _store.CompleteIpcRequestAsync(request.RequestId,serialized,CancellationToken.None).ConfigureAwait(false);
        return response;
    }

    private async Task WriteErrorAsync(StreamWriter writer, string code, string message)
        => await WriteEnvelopeAsync(writer, new IpcEnvelope
        {
            IsResponse = true,
            Success = false,
            ErrorCode = code,
            ErrorMessage = message
        }).ConfigureAwait(false);

    private async Task WriteEnvelopeAsync(StreamWriter writer, IpcEnvelope envelope)
    {
        var serialized = JsonSerializer.Serialize(envelope, _json);
        var responseBytes = Encoding.UTF8.GetByteCount(serialized);
        if (responseBytes > ProtocolConstants.MaximumMessageBytes)
        {
            var payloadBytes = Encoding.UTF8.GetByteCount(envelope.PayloadJson ?? string.Empty);
            _logger.LogWarning(
                "Named pipe response exceeded {MaximumMessageBytes} bytes; returning a bounded error. RequestId={RequestId} Type={Type} ResponseBytes={ResponseBytes} PayloadBytes={PayloadBytes}",
                ProtocolConstants.MaximumMessageBytes,
                envelope.RequestId,
                envelope.Type,
                responseBytes,
                payloadBytes);
            serialized = JsonSerializer.Serialize(new IpcEnvelope
            {
                RequestId = envelope.RequestId,
                Type = envelope.Type,
                IsResponse = true,
                Success = false,
                ErrorCode = "MESSAGE_TOO_LARGE",
                ErrorMessage = "IPC response exceeded the configured limit."
            }, _json);
        }
        await writer.WriteLineAsync(serialized).ConfigureAwait(false);
    }

    private static IpcEnvelope Error(IpcEnvelope request,string code,string message)
        => new()
        {
            RequestId=request.RequestId,
            Type=request.Type,
            IsResponse=true,
            Success=false,
            ErrorCode=code,
            ErrorMessage=message,
            PayloadJson="{}"
        };
}
