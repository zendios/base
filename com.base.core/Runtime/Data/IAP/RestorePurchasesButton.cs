using UnityEngine;
using UnityEngine.UI;

namespace Base
{
    /// <summary>
    /// "Restore purchases" button (App Store rule): Remove Ads / VIP the player bought come back (IAPManager.RestorePurchases).
    /// Shown on iOS with Unity IAP only; it hides itself elsewhere (Android gets them back by itself at launch).
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class RestorePurchasesButton : MonoBehaviour
    {
        private void Awake()
        {
#if USE_IN_APP_PURCHASE
            if (Application.platform == RuntimePlatform.IPhonePlayer)
            {
                GetComponent<Button>().onClick.AddListener(IAPManager.RestorePurchases);
                return;
            }
#endif
            gameObject.SetActive(false);
        }
    }
}
