using System;
using System.Collections.Generic;

using Avalonia.Input;

namespace SourceGit.Models
{
    internal enum RepositoryShortcutAction
    {
        Tabs, Views, Branches, Graph, Changes, ChangeDetail, Toolbar,
        Fetch, Pull, Push, Stash, NewBranch, Refresh, DiscardAll,
    }

    internal sealed record RepositoryShortcut(RepositoryShortcutAction Action, string Label, KeyGesture Default)
    {
        private static readonly KeyModifiers Command = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;

        public static IReadOnlyList<RepositoryShortcut> All { get; } =
        [
            new(RepositoryShortcutAction.Tabs, "Shortcuts.Tabs", new(Key.D0)),
            new(RepositoryShortcutAction.Views, "Shortcuts.Views", new(Key.D1)),
            new(RepositoryShortcutAction.Branches, "Shortcuts.Branches", new(Key.D2)),
            new(RepositoryShortcutAction.Graph, "Shortcuts.Graph", new(Key.D3)),
            new(RepositoryShortcutAction.Changes, "Shortcuts.Changes", new(Key.D4)),
            new(RepositoryShortcutAction.ChangeDetail, "Shortcuts.ChangeDetail", new(Key.D5)),
            new(RepositoryShortcutAction.Toolbar, "Shortcuts.Toolbar", new(Key.D6)),
            new(RepositoryShortcutAction.Fetch, "Hotkeys.Repo.Fetch", new(Key.Down, Command)),
            new(RepositoryShortcutAction.Pull, "Hotkeys.Repo.Pull", new(Key.Down, Command | KeyModifiers.Shift)),
            new(RepositoryShortcutAction.Push, "Hotkeys.Repo.Push", new(Key.Up, Command | KeyModifiers.Shift)),
            new(RepositoryShortcutAction.Stash, "Stash", null),
            new(RepositoryShortcutAction.NewBranch, "Hotkeys.Repo.CreateBranch", new(Key.B, Command)),
            new(RepositoryShortcutAction.Refresh, "Hotkeys.Repo.Refresh", new(Key.F5)),
            new(RepositoryShortcutAction.DiscardAll, "Shortcuts.DiscardAll", new(Key.Delete, Command | KeyModifiers.Shift)),
        ];

        public KeyGesture GetGesture(Dictionary<string, string> overrides)
        {
            if (overrides == null || !overrides.TryGetValue(Action.ToString(), out var value))
                return Default;
            if (string.IsNullOrEmpty(value))
                return null;

            try
            {
                var gesture = KeyGesture.Parse(value);
                return IsAllowed(gesture) ? gesture : Default;
            }
            catch (Exception ex) when (ex is ArgumentException or FormatException or OverflowException)
            {
                return Default;
            }
        }

        public bool IsAllowed(KeyGesture gesture)
        {
            var (key, modifiers) = (NormalizeKey(gesture.Key), gesture.KeyModifiers);
            if (key is Key.None or Key.System or Key.ImeProcessed or Key.DeadCharProcessed or
                Key.Escape or Key.Tab or Key.Enter or Key.LeftCtrl or Key.RightCtrl or
                Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin or Key.Apps)
                return false;

            if ((modifiers & (KeyModifiers.Control | KeyModifiers.Alt)) == (KeyModifiers.Control | KeyModifiers.Alt) ||
                ViewModels.WorkspacePreset.GetSlot(key, modifiers & ~KeyModifiers.Shift) != 0)
                return false;

            if (modifiers == KeyModifiers.None)
                return (Action <= RepositoryShortcutAction.Toolbar && key is >= Key.D0 and <= Key.D9) ||
                       (key is >= Key.F2 and <= Key.F24 && key != Key.F5) ||
                       (key == Key.F5 && Action == RepositoryShortcutAction.Refresh);

            if (modifiers.HasFlag(Command) && key is Key.W or Key.Q or Key.T or Key.L or Key.R or Key.P or Key.F or
                Key.E or Key.D1 or Key.D2 or Key.D3 or Key.OemComma or Key.OemPlus or Key.OemMinus)
                return false;

            return !(key == Key.OemTilde && modifiers == KeyModifiers.Control) &&
                   !(modifiers == (Command | KeyModifiers.Shift) && key == Key.B) &&
                   !(modifiers == KeyModifiers.Alt && key is Key.F4 or Key.Up or Key.Down) &&
                   !(OperatingSystem.IsMacOS() && modifiers == (Command | KeyModifiers.Alt) && key is Key.Left or Key.Right);
        }

        public static bool Matches(KeyGesture gesture, Key key, KeyModifiers modifiers) =>
            gesture != null && NormalizeKey(gesture.Key) == NormalizeKey(key) && gesture.KeyModifiers == modifiers;

        public static Key NormalizeKey(Key key) => key is >= Key.NumPad0 and <= Key.NumPad9
            ? Key.D0 + (key - Key.NumPad0)
            : key;

        public static string Describe(KeyGesture gesture) => gesture?.ToString("p", null) ?? Text("Shortcuts.Unassigned");

        public static string Text(string key, params object[] args)
        {
            var text = App.Text(key, args);
            if (text != $"Text.{key}" || Avalonia.Application.Current?.Resources["en_US"] is not Avalonia.Controls.ResourceDictionary english ||
                !english.TryGetResource(text, null, out var value) || value is not string fallback)
                return text;

            return args.Length > 0 ? string.Format(fallback, args) : fallback;
        }
    }
}
