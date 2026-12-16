# Same-profile evidence for Tasks 1 and 2

Product SHA b78eee24f480de0b9f0d6d59d1442ca964b59188. The isolated Playnite profile is .tmp/comfort-host-b78-20261216/profile. Its Playnite extension, Worker database, logs, and private pipe use that profile. The host handshake identifies both the app and Worker as 0.6.73.0.

## Task 1

The Playnite library has two games named GSC Audit Synthetic 001 with distinct stable Playnite IDs c089e86b-326e-41d7-82c0-90170a9cbd09 and e4e564aa-7824-4da3-b1e0-a1c197a3d3bf. The save sources use separate source-a and source-b directories. Game A has one backup and B has seven. Comparing B's baseline and later backup shows one added file, one modified file, and no removed files. Reversing A/B shows zero added, one modified, and one removed.

Three distinct synthetic game captures are assigned to B. One offline media item remains in the unassigned inbox. The evidence includes the seed manifest, capture hashes, history views, comparison, and inbox state. This satisfies the data-host scenario for Task 1.

## Task 2

The same profile has rendered comparison, directory grouping, reversed A/B, current-game notification filtering, mark-visible-as-read, three selected recap items with reordered preview, and an offline inbox item. The notification state records eight B items changed to read while A and global records remain unread.

Images are RenderTargetBitmap captures from loaded WPF views in the Playnite process. The test invoked real ViewModel commands, with some selected values set by test helper code. The directory checkbox state is visible, but expansion through physical keyboard input was not tested. The recap PNG was produced by the application renderer without operating the OS save dialog.

On 2026-12-16 Playnite was started with this isolated profile and showed the synthetic-game page with a healthy Worker. Windows-MCP then rejected the action to focus Playnite because the active window was ChatGPT and its taskbar item could not be tied to the isolated process. No keyboard input was sent. A shutdown request targeting this exact profile returned 0; the host and Worker both exited. The attempt identity and outcome are in [task2-input-attempt-20261216.json](task2-input-attempt-20261216.json). Task 2 remains pending until directory expansion and A/B keyboard reversal are performed in the input desktop.

## Evidence boundary

These captures show the actual loaded Playnite page rendered by its host process. They do not prove physical foreground capture, real keyboard input, screen-reader support, or reduced-motion behavior. All game data and media are synthetic.

The root entry, TRX, install identity and Windows baseline/SDK 10 job for this product SHA are recorded in the [current-b78 host record](../README.md) and [Task 13 freeze record](../../../task-13-freeze-20261216/README.md). This supplement contains no product source changes.
