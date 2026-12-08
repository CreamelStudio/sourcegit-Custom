using System.Collections.Generic;
using System.Linq;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;

using SourceGit.Models;

namespace SourceGit.Views
{
    public partial class ShortcutSettings : UserControl
    {
        public ShortcutSettings()
        {
            InitializeComponent();
            Instructions.Text = RepositoryShortcut.Text("Shortcuts.Instructions");
            AddHandler(KeyDownEvent, OnCaptureKeyDown, RoutingStrategies.Tunnel);

            foreach (var shortcut in RepositoryShortcut.All)
            {
                var label = RepositoryShortcut.Text(shortcut.Label);
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,128,72,86") };
                row.Children.Add(new TextBlock { Text = label, TextWrapping = Avalonia.Media.TextWrapping.Wrap });

                var edit = AddButton(row, 1, RepositoryShortcut.Describe(shortcut.GetGesture(Overrides)));
                edit.Click += (_, _) =>
                {
                    EndCapture();
                    _capturing = shortcut;
                    edit.Focus();
                    edit.Content = RepositoryShortcut.Text("Shortcuts.Listening");
                };
                edit.LostFocus += (_, _) =>
                {
                    if (_capturing == shortcut)
                        EndCapture();
                };
                _buttons.Add(shortcut, edit);

                var clear = AddButton(row, 2, RepositoryShortcut.Text("Shortcuts.Clear"));
                clear.Click += (_, _) => Assign(shortcut, null, false);
                var reset = AddButton(row, 3, RepositoryShortcut.Text("Shortcuts.Reset"));
                reset.Click += (_, _) => Assign(shortcut, shortcut.Default, true);
                ShortcutRows.Children.Add(row);
            }
        }

        private static Button AddButton(Grid row, int column, string text)
        {
            var button = new Button
            {
                Content = text,
                Margin = new Thickness(4, 0, 0, 0),
                Padding = new Thickness(4, 2),
                MinHeight = 27,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Center,
            };
            Grid.SetColumn(button, column);
            row.Children.Add(button);
            return button;
        }

        private void OnCaptureKeyDown(object sender, KeyEventArgs e)
        {
            if (_capturing == null)
                return;

            e.Handled = true;
            if (e.Key == Key.Escape)
            {
                EndCapture();
                return;
            }

            if (e.Key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin)
                return;

            var gesture = new KeyGesture(RepositoryShortcut.NormalizeKey(e.Key), e.KeyModifiers);
            if (_capturing.IsAllowed(gesture))
                Assign(_capturing, gesture, false);
            else
                ShortcutStatus.Text = RepositoryShortcut.Text("Shortcuts.Unavailable");
        }

        private void Assign(RepositoryShortcut shortcut, KeyGesture gesture, bool reset)
        {
            if (gesture != null)
            {
                var conflict = RepositoryShortcut.All.FirstOrDefault(x =>
                    x != shortcut && RepositoryShortcut.Matches(x.GetGesture(Overrides), gesture.Key, gesture.KeyModifiers));
                if (conflict != null)
                {
                    ShortcutStatus.Text = RepositoryShortcut.Text("Shortcuts.Conflict", RepositoryShortcut.Text(conflict.Label));
                    return;
                }
            }

            var overrides = ViewModels.Preferences.Instance.KeyboardShortcuts ??= new();
            if (reset)
                overrides.Remove(shortcut.Action.ToString());
            else
                overrides[shortcut.Action.ToString()] = gesture?.ToString() ?? string.Empty;

            EndCapture();
            _buttons[shortcut].Content = RepositoryShortcut.Describe(gesture);
            ViewModels.Preferences.Instance.Save();
        }

        private void EndCapture()
        {
            if (_capturing is { } shortcut)
            {
                _capturing = null;
                _buttons[shortcut].Content = RepositoryShortcut.Describe(shortcut.GetGesture(Overrides));
            }

            ShortcutStatus.Text = string.Empty;
        }

        private static Dictionary<string, string> Overrides => ViewModels.Preferences.Instance.KeyboardShortcuts;
        private readonly Dictionary<RepositoryShortcut, Button> _buttons = new();
        private RepositoryShortcut _capturing;
    }
}
