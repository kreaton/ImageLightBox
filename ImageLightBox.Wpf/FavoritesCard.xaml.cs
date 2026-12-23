using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ImageLightBox.Core;

namespace ImageLightBox.Wpf;

/// <summary>The list of favorite folders, to open one or remove it. The main window saves them.</summary>
public partial class FavoritesCard : UserControl
{
    private List<string> _folders = [];

    public FavoritesCard() => InitializeComponent();

    public event Action? Closed;

    /// <summary>The folder to open. Raised after the card has closed.</summary>
    public event Action<string>? FolderChosen;

    /// <summary>A folder was taken out of the list the card was opened with.</summary>
    public event Action? Removed;

    /// <param name="folders">The favorites. The card removes from this list itself.</param>
    /// <param name="current">The folder that is open now, which is selected if it is a favorite.</param>
    public void Open(List<string> folders, string? current)
    {
        _folders = folders;
        Load(selectPath: Favorites.Contains(folders, current) ? Favorites.Normalize(current!) : null);
        Visibility = Visibility.Visible;
        Dispatcher.BeginInvoke(FocusRow, DispatcherPriority.Input);
    }

    public void Close()
    {
        Visibility = Visibility.Collapsed;
        Closed?.Invoke();
    }

    /// <summary>Keys go here first while the card is open. Arrows, Tab and Enter on a focused button work as usual.</summary>
    public void HandleKey(KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape:
            case Key.D when Keyboard.Modifiers == ModifierKeys.Control:
                Close();
                break;
            case Key.Enter when List.IsKeyboardFocusWithin:
                OpenSelected();
                break;
            case Key.Delete when List.SelectedItem is FavoriteFolder favorite:
                Remove(favorite);
                break;
            default:
                return;
        }
        e.Handled = true;
    }

    /// <summary>Fills the list and selects <paramref name="selectPath"/>, or else the first folder that can be opened.</summary>
    private void Load(string? selectPath)
    {
        var favorites = Favorites.List(_folders, Directory.Exists);
        List.ItemsSource = favorites;
        List.SelectedItem =
            favorites.FirstOrDefault(f => string.Equals(f.Path, selectPath, StringComparison.OrdinalIgnoreCase))
            ?? favorites.FirstOrDefault(f => f.IsAvailable)
            ?? favorites.FirstOrDefault();
        if (List.SelectedItem is not null)
            List.ScrollIntoView(List.SelectedItem);

        var missing = favorites.Count(f => !f.IsAvailable);
        Hint.Text = favorites.Count == 0
            ? "No favorites yet. Open a folder and click the star after its path to add it here."
            : (favorites.Count == 1 ? "1 folder" : $"{favorites.Count} folders")
              + (missing > 0 ? $" ({missing} not available right now, shown dimmed)" : "");
        UpdateOpenButton();
    }

    private void FocusRow()
    {
        if (List.SelectedItem is not null
            && List.ItemContainerGenerator.ContainerFromItem(List.SelectedItem) is ListBoxItem row)
            row.Focus();
        else
            List.Focus();
    }

    private void UpdateOpenButton() => OpenButton.IsEnabled = List.SelectedItem is FavoriteFolder { IsAvailable: true };

    private void OpenSelected()
    {
        if (List.SelectedItem is not FavoriteFolder favorite)
            return;
        // Again: a drive can have been unplugged while the card was open.
        if (!Directory.Exists(favorite.Path))
        {
            Load(favorite.Path);
            return;
        }
        Close();
        FolderChosen?.Invoke(favorite.Path);
    }

    private void Remove(FavoriteFolder favorite)
    {
        var index = List.Items.IndexOf(favorite);
        Favorites.Remove(_folders, favorite.Path);
        Removed?.Invoke();
        Load(selectPath: null);
        if (List.Items.Count > 0)
            List.SelectedIndex = Math.Clamp(index, 0, List.Items.Count - 1);
        UpdateOpenButton();
        Dispatcher.BeginInvoke(FocusRow, DispatcherPriority.Input);
    }

    private void OnRemove(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is FavoriteFolder favorite)
            Remove(favorite);
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateOpenButton();

    private void OnOpen(object sender, RoutedEventArgs e) => OpenSelected();

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    private void OnOutsideClick(object sender, MouseButtonEventArgs e) => Close();

    // A click on the card itself must not reach the dimmed area behind it.
    private void OnCardClick(object sender, MouseButtonEventArgs e) => e.Handled = true;

    // Double-clicking a row opens it. The remove button, scrollbar and empty space don't.
    private void OnDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source
            && ItemsControl.ContainerFromElement(List, source) is ListBoxItem
            && FindAncestor<Button>(source) is null)
            OpenSelected();
    }

    private static T? FindAncestor<T>(DependencyObject? element) where T : DependencyObject
    {
        while (element is not null and not T)
            element = element is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(element)
                : LogicalTreeHelper.GetParent(element);
        return element as T;
    }
}
