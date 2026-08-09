using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Aml.Editor.Plugin.MtpControl.Behaviors;

/// <summary>
/// Scroll-into-view for the service list, driven by an explicit expand click and nothing else.
///
/// <para>This must not be bound to <c>IsExpanded</c>. The panel repaints on every subscription
/// callback, and a refresh that restores the expanded row would re-fire the scroll and move the
/// viewport under the operator's hand while they are reaching for a control. The one-shot
/// <c>ExpandRequested</c> event is the trigger precisely because a refresh cannot raise it.</para>
/// </summary>
internal sealed class ExpandIntoViewBehavior
{
    private readonly ScrollViewer _scroller;
    private readonly ItemsControl _list;

    internal ExpandIntoViewBehavior(ScrollViewer scroller, ItemsControl list)
    {
        _scroller = scroller;
        _list = list;
    }

    /// <summary>Call from the view model's ExpandRequested handler, on the UI thread.</summary>
    internal void BringIntoView(string refId)
    {
        // the row was expanded this tick; let WPF measure the new body before deciding
        _scroller.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            var container = _list.ItemContainerGenerator.Items
                .Select((item, i) => (item, i))
                .Where(t => (t.item as ViewModels.ServiceRowViewModel)?.RefId == refId)
                .Select(t => _list.ItemContainerGenerator.ContainerFromIndex(t.i) as FrameworkElement)
                .FirstOrDefault();
            if (container is null) return;

            var transform = container.TransformToAncestor(_scroller);
            var top = transform.Transform(new Point(0, 0)).Y;
            var bottom = top + container.ActualHeight;

            var fitsAlready = top >= 0 && bottom <= _scroller.ViewportHeight;
            if (fitsAlready) return;

            _scroller.ScrollToVerticalOffset(_scroller.VerticalOffset + top);
        });
    }
}
