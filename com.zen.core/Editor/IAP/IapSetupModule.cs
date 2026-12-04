using System.Collections.Generic;
using Base.Setup;
using UnityEditor;
using UnityEngine;

namespace Base
{
    /// <summary>IAP: the game's IAPSettings (products, Remove Ads product). The details are in Base > Hub > IAP Config.</summary>
    internal class IapSetupModule : ISetupModule
    {
        public string Name => "IAP";
        public int Order => 20;

        public IEnumerable<SetupIssue> Check()
        {
            var settings = SetupUtil.FindResource<IAPSettings>(IAPSettings.ResourcePath);
            string productId = IAPSettings.GetRemoveAdsProductId(settings);
            if (settings == null)
                yield return new SetupIssue
                {
                    message = $"No IAPSettings in the game: the Remove ADs buttons buy {productId}. Create it to set another id.",
                    type = MessageType.Info,
                    fixLabel = "Create",
                    fix = () => SetupUtil.CreateResource<IAPSettings>(IAPSettings.ResourcePath),
                };
            else
                foreach (var issue in HubIap.Check(settings))
                {
                    issue.fixLabel = "Open IAP";
                    issue.fix = () => BaseHub.Open("IAP Config");
                    yield return issue;
                }
        }
    }
}
