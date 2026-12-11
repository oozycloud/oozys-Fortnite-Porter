using System.Windows;
using System.Windows.Controls;

namespace FortniteObj;

public partial class MainWindow
{
    private bool _updatingSeriesFilter;

    private void UpdateSeriesFilterVisibility()
    {
        SeriesFilterPanel.Visibility = IsFortnite ? Visibility.Visible : Visibility.Collapsed;
        if (IsFortnite || SeriesFilter.SelectedIndex == 0) return;
        _updatingSeriesFilter = true;
        try { SeriesFilter.SelectedIndex = 0; }
        finally { _updatingSeriesFilter = false; }
    }

    private void SeriesFilter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_updatingSeriesFilter) RefreshFilter();
    }
}
