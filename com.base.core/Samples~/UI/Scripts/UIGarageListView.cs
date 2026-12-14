/// <summary>
/// The scrolling list of one garage tab: one UIGarageItem per item of the tab's SampleGarageDatas. A tapped item becomes
/// the selected one and glides to the start of the list (UIItemListView + UIScrollToElement); UIScrollEdgeEffect on the
/// ScrollRect fades the items at the two ends.
/// </summary>
public class UIGarageListView : UIItemListView<UIGarageItem, SampleGarageItem>
{
    private SampleGarageDatas source;

    /// <summary>Shows the items of this tab and selects the one in use, without a glide.</summary>
    public void Show(SampleGarageDatas datas)
    {
        source = datas;
        SetItems(datas.list);
        Select(datas.list.IndexOf(datas.current), true);
    }

    protected override void Bind(UIGarageItem view, SampleGarageItem data, int index)
    {
        view.OnClicked = OnItemClicked;
        view.Set(data, GarageShop.StateOf(data, data == source.current, GarageShop.Wins));
        view.SetSelectedInstant(index == CurrentIndex);
    }

    protected override void OnSelectionChanged(UIGarageItem view, SampleGarageItem data, bool isSelected) =>
        view.SetSelected(isSelected);

    private void OnItemClicked(UIGarageItem view) => Select(view);
}
