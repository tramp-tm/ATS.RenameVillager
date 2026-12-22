using System;
using UniverseLib.UI.Widgets.ScrollView;

namespace ATS.RenameVillager;

internal sealed class ListHandler<TCell>(Func<int> entriesCount, Action<TCell, int> bindCell)
    : ICellPoolDataSource<TCell> where TCell : PanelCell
{
    public int ItemCount { get; private set; }

    public void OnCellBorrowed(TCell cell)
    {
        // SetCell binds the row once the pool supplies its index.
    }

    public void SetCell(TCell cell, int index)
    {
        if (ItemCount == 0) RefreshData();
        if (index < 0 || index >= ItemCount)
        {
            cell.Disable();
            return;
        }
        cell.Enable();
        bindCell(cell, index);
    }

    internal void RefreshData() => ItemCount = entriesCount();
}