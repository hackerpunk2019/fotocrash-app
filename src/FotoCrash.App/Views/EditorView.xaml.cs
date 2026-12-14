using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using FotoCrash.App.ViewModels;

namespace FotoCrash.App.Views;

public partial class EditorView : UserControl
{
    private Point _dragStart;
    private bool _dragPending;
    private PhotoItemViewModel? _dragPhoto;
    private bool _accordionBusy;

    public EditorView()
    {
        InitializeComponent();
    }

    private void SidebarRoot_OnExpanded(object sender, RoutedEventArgs e) =>
        CollapseSiblingExpanders(SidebarAccordion, sender as Expander);

    private void VerbaleSub_OnExpanded(object sender, RoutedEventArgs e) =>
        CollapseSiblingExpanders(VerbaleAccordion, sender as Expander);

    private void CollapseSiblingExpanders(Panel? panel, Expander? opened)
    {
        if (_accordionBusy || panel is null || opened is null)
            return;

        _accordionBusy = true;
        try
        {
            foreach (var child in panel.Children.OfType<Expander>())
            {
                if (!ReferenceEquals(child, opened) && child.IsExpanded)
                    child.IsExpanded = false;
            }
        }
        finally
        {
            _accordionBusy = false;
        }
    }

    private void PhotosList_OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragPending = false;
        _dragPhoto = null;

        if (e.OriginalSource is not DependencyObject source)
            return;

        // Solo dall'anteprima/handle: ComboBox e TextBox restano editabili.
        if (FindTaggedAncestor(source, "DragHandle") is null)
            return;

        var item = FindAncestor<ListBoxItem>(source);
        if (item?.DataContext is not PhotoItemViewModel photo)
            return;

        _dragStart = e.GetPosition(null);
        _dragPending = true;
        _dragPhoto = photo;
        PhotosList.SelectedItem = photo;
    }

    private void PhotosList_OnPreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragPending || _dragPhoto is null)
            return;
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            _dragPending = false;
            return;
        }

        var pos = e.GetPosition(null);
        if (Math.Abs(pos.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(pos.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;

        _dragPending = false;
        DragDrop.DoDragDrop(PhotosList, _dragPhoto, DragDropEffects.Move);
    }

    private void PhotosList_OnDragOver(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(typeof(PhotoItemViewModel)))
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            return;
        }

        e.Effects = DragDropEffects.Move;
        e.Handled = true;
    }

    private void PhotosList_OnDrop(object sender, DragEventArgs e)
    {
        if (DataContext is not EditorViewModel vm)
            return;
        if (e.Data.GetData(typeof(PhotoItemViewModel)) is not PhotoItemViewModel dragged)
            return;

        var from = vm.Photos.IndexOf(dragged);
        if (from < 0)
            return;

        var target = FindPhotoUnder(e.OriginalSource as DependencyObject);
        var to = target is null ? vm.Photos.Count - 1 : vm.Photos.IndexOf(target);
        if (to < 0)
            to = vm.Photos.Count - 1;

        vm.ReorderPhoto(from, to);
        e.Handled = true;
    }

    private void PhotosList_OnGiveFeedback(object sender, GiveFeedbackEventArgs e)
    {
        e.UseDefaultCursors = true;
        e.Handled = true;
    }

    private static PhotoItemViewModel? FindPhotoUnder(DependencyObject? source)
    {
        var item = FindAncestor<ListBoxItem>(source);
        return item?.DataContext as PhotoItemViewModel;
    }

    private static DependencyObject? FindTaggedAncestor(DependencyObject? current, string tag)
    {
        while (current is not null)
        {
            if (current is FrameworkElement fe
                && fe.Tag is string s
                && string.Equals(s, tag, StringComparison.Ordinal))
                return current;
            current = VisualTreeHelper.GetParent(current);
        }

        return null;
    }

    private static T? FindAncestor<T>(DependencyObject? current) where T : DependencyObject
    {
        while (current is not null)
        {
            if (current is T match)
                return match;
            current = VisualTreeHelper.GetParent(current);
        }

        return null;
    }
}
