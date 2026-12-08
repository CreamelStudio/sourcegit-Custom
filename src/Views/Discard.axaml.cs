using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace SourceGit.Views
{
    public partial class Discard : UserControl
    {
        public Discard()
        {
            InitializeComponent();
        }

        protected override void OnLoaded(RoutedEventArgs e)
        {
            base.OnLoaded(e);
            if (DataContext is ViewModels.Discard { Mode: ViewModels.DiscardAllMode })
                Focus(NavigationMethod.Directional);
        }
    }
}
