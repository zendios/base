using System.Collections.Generic;
using System.Linq;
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
            {
                var summary = Summary(HubIap.Check(settings).ToList());
                if (summary != null)
                    yield return summary;
            }
        }

        /// <summary>
        /// Setup shows IAP as one row: how many errors and warnings IAP Config has (their texts in the tooltip) and one
        /// button that opens the tab. Null = nothing to do (notes alone are not a row here).
        /// </summary>
        internal static SetupIssue Summary(List<SetupIssue> issues)
        {
            var open = issues.Where(x => x.type == MessageType.Error || x.type == MessageType.Warning).ToList();
            if (open.Count == 0)
                return null;
            return new SetupIssue
            {
                title = open.Count == 1 ? "1 thing to check in IAP Config" : $"{open.Count} things to check in IAP Config",
                message = string.Join("\n", open.Select(x => x.message)),
                type = open.Any(x => x.type == MessageType.Error) ? MessageType.Error : MessageType.Warning,
                fixLabel = "Open IAP",
                fix = () => BaseHub.Open("IAP Config"),
            };
        }
    }
}
