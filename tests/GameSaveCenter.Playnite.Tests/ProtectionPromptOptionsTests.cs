using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Infrastructure;
using Playnite.SDK;
using Xunit;

namespace GameSaveCenter.Playnite.Tests
{
    public sealed class ProtectionPromptOptionsTests
    {
        [Fact]
        public void NativeChoicesPreserveLabelsAndUseDeferAsDefaultAndCancel()
        {
            var options = new ProtectionPromptOptions(new UiChoiceEventArgs(
                "标题", "消息", "开启退出备份", "以后再说", "不再提醒"));

            Assert.Collection(options.Items,
                item => { Assert.Equal("开启退出备份", item.Title); Assert.False(item.IsDefault); Assert.False(item.IsCancel); },
                item => { Assert.Equal("以后再说", item.Title); Assert.True(item.IsDefault); Assert.True(item.IsCancel); },
                item => { Assert.Equal("不再提醒", item.Title); Assert.False(item.IsDefault); Assert.False(item.IsCancel); });
            Assert.Equal(ProtectionPromptChoice.EnableRecommended, options.Resolve(options.Items[0]));
            Assert.Equal(ProtectionPromptChoice.Later, options.Resolve(options.Items[1]));
            Assert.Equal(ProtectionPromptChoice.NeverRemind, options.Resolve(options.Items[2]));
        }

        [Fact]
        public void MissingOrUnknownSelectionNeverEnablesOrDismissesProtection()
        {
            var options = new ProtectionPromptOptions(new UiChoiceEventArgs("标题", "消息", "开启", "稍后", "不再"));
            Assert.Null(options.Resolve(null));
            Assert.Null(options.Resolve(new MessageBoxOption("未知", false, false)));
            Assert.Equal(ProtectionPromptChoice.EnableRecommended, options.Resolve(new MessageBoxOption("开启", false, false)));
            var duplicate = new ProtectionPromptOptions(new UiChoiceEventArgs("标题", "消息", "相同", "稍后", "相同"));
            Assert.Null(duplicate.Resolve(duplicate.Items[0]));
        }
    }
}
