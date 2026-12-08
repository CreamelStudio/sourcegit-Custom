using System.Linq;

using SourceGit.Models;

namespace SourceGit.Views
{
    public partial class Hotkeys : ChromelessWindow
    {
        public Hotkeys()
        {
            CloseOnESC = true;
            InitializeComponent();

            var overrides = ViewModels.Preferences.Instance.KeyboardShortcuts;
            string Describe(RepositoryShortcutAction action) =>
                RepositoryShortcut.Describe(RepositoryShortcut.All.First(x => x.Action == action).GetGesture(overrides));

            NewBranchShortcut.Text = Describe(RepositoryShortcutAction.NewBranch);
            FetchShortcut.Text = Describe(RepositoryShortcutAction.Fetch);
            PullShortcut.Text = Describe(RepositoryShortcutAction.Pull);
            PushShortcut.Text = Describe(RepositoryShortcutAction.Push);
            RefreshShortcut.Text = Describe(RepositoryShortcutAction.Refresh);
            ShortcutSettingsHelp.Text = RepositoryShortcut.Text("Shortcuts.Help");
        }
    }
}
