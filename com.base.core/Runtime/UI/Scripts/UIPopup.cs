using UnityEngine;

/// <summary>
/// A popup over the screens. Every active popup is on UIManager's popup stack (top = last opened), so
/// UIManager.ClosePopup() closes the top one. A popup closes only through its own buttons (or code): a tap on its dim
/// background (PopupBackground of Popup_Base) and the back key do nothing, so neither can skip a reward, a revive or a
/// purchase.
/// UIPopupBase&lt;T&gt; adds the Resources-loaded singleton (UIPopupX.Show()).
/// </summary>
public abstract class UIPopup : UIView
{
    protected virtual void OnEnable()
    {
        UIManager.Instance.RegisterPopup(this);
    }

    protected virtual void OnDisable()
    {
        if (UIManager.HasInstance)
            UIManager.Instance.UnregisterPopup(this);
    }

    /// <summary>The back key does nothing while a popup is open, and the screen below does not get it either.</summary>
    public override bool OnBack() => true;
}
