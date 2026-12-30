using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Base;
using TMPro;

#if USE_IN_APP_UPDATE && UNITY_ANDROID
//1. Download:
// - com.google.external-dependency-manager.tgz from https://dl.google.com/games/registry/unity/com.google.external-dependency-manager/com.google.external-dependency-manager-1.2.177.tgz
// - com.google.android.appbundle.tgz from https://dl.google.com/games/registry/unity/com.google.android.appbundle/com.google.android.appbundle-1.9.0.tgz
// - com.google.play.appupdate.tgz from https://dl.google.com/games/registry/unity/com.google.play.appupdate/com.google.play.appupdate-1.8.1.tgz
// - com.google.play.common.tgz from https://dl.google.com/games/registry/unity/com.google.play.common/com.google.play.common-1.8.2.tgz
// - com.google.play.core.tgz from https://dl.google.com/games/registry/unity/com.google.play.core/com.google.play.core-1.8.2.tgz

//2. Copy all packages downloaded to ProjectFolder/Packages

//3. Add all packages to Project from Packages Manager --> Add package from tarball --> Browse packages

using Google.Play.Common;
using Google.Play.AppUpdate;
#endif


public class InAppUpdate : MonoBehaviour
{
    public GameObject content;
    public Button updateButton;
    public Button laterButton;
    public TextMeshProUGUI updateStatus;

    protected string TAG = "IN_APP_UPDATE ";
#if USE_IN_APP_UPDATE && UNITY_ANDROID
    protected AppUpdateManager appUpdateManager;
    protected AppUpdateInfo appUpdateInfo;
#endif

    public static InAppUpdate Instance = null;

    protected Action<string> OnUpdateError;

    // A forced update (GameConfig.forceVersion): the popup stays until the game is updated.
    private bool isForced;

    private void Awake()
    {
        Instance = this;
        if (content != null)
            content.SetActive(false);
        SetStatus(BaseText.UpdateWait);

    }

    private void Start()
    {
        updateButton.onClick.AddListener(() =>
        {
            AnalyticsManager.LogEvent("iau_click_update");
            SetStatus(BaseText.UpdateChecking);
            updateButton.interactable = false;
            laterButton.interactable = false;
            StopAllCoroutines();

            StartCoroutine(CheckForUpdate((onAvailable) =>
            {
                if (onAvailable)
                {
                    StartCoroutine(UpdateApp((onUpdateError) =>
                    {
                        OnUpdateError?.Invoke(onUpdateError);

                        if (string.IsNullOrEmpty(onUpdateError))
                            content.SetActive(false);
                        else
                            AllowRetry();
                    }));
                }
                else if (isForced)
                {
                    AllowRetry();
                }
                else
                {
                    OnUpdateError?.Invoke("not_available");
                    content.SetActive(false);
                }
            }));
        });

        laterButton.onClick.AddListener(() =>
        {
            AnalyticsManager.LogEvent("iau_click_later");
            updateButton.interactable = false;
            laterButton.interactable = false;
            OnUpdateError?.Invoke("later");
            content.SetActive(false);
        });
    }

    private void SetStatus(BaseText id) => BaseTexts.SetText(updateStatus, BaseTexts.Get(id, updateStatus.font));

    /// <summary>
    /// The update did not start or failed: the buttons work again. A forced update that Google Play cannot do in the game
    /// (no update offered to this device yet, no Play Store, iOS) sends the player to the store page.
    /// </summary>
    private void AllowRetry()
    {
        updateButton.interactable = true;
        laterButton.interactable = true;
        if (!isForced)
            return;
        SetStatus(BaseText.UpdateInStore);
        Base.Ads.AdsManager.OpenStorePage("force_update");
    }

    /// <summary>
    /// Check New Version Code Update Availability
    /// </summary>
    /// <param name="isAvaiable">if isAvaiable == true --> call DOShow</param>
    /// <returns></returns>
    public IEnumerator CheckForUpdate(Action<bool> isAvaiable)
    {
        if (Application.platform != RuntimePlatform.Android)
        {
            updateButton.interactable = false;
            isAvaiable?.Invoke(false);
            yield break;
        }

#if USE_IN_APP_UPDATE && UNITY_ANDROID
        AnalyticsManager.LogEvent("iau_check");
        updateButton.interactable = false;
        yield return new WaitForEndOfFrame();

        Debug.Log(TAG + "GetAppUpdateInfo");
        SetStatus(BaseText.UpdateChecking);
        appUpdateManager = new AppUpdateManager();
        if (appUpdateManager == null)
        {
            isAvaiable?.Invoke(false);
            yield break;
        }

        PlayAsyncOperation<AppUpdateInfo, AppUpdateErrorCode> updateInfo = appUpdateManager.GetAppUpdateInfo();
        if (updateInfo == null)
        {
            isAvaiable?.Invoke(false);
            yield break;
        }

        yield return updateInfo; // Wait until the asynchronous operation completes.

        while (!updateInfo.IsDone)
            yield return null;

        if (updateInfo.IsSuccessful)
        {
            Debug.Log(TAG + "GetAppUpdateInfo SUCCESS");
            appUpdateInfo = updateInfo.GetResult();
            // Check AppUpdateInfo's UpdateAvailability, UpdatePriority, IsUpdateTypeAllowed(), etc. and decide whether to ask the user to start an in-app update.
            if (appUpdateInfo != null)
            {
                var updateAvailability = appUpdateInfo.UpdateAvailability;
                var appUpdateStatus = appUpdateInfo.AppUpdateStatus;
                var availableVersionCode = appUpdateInfo.AvailableVersionCode;

                Debug.Log(TAG + "Status: " + updateAvailability.ToString() + " AppUpdateStatus: " + appUpdateStatus.ToString() + " VersionCode: " + availableVersionCode);

                AnalyticsManager.LogEvent("iau_check_" + FirebaseManager.ToSnakeCase(updateAvailability.ToString()));
                if (updateAvailability == UpdateAvailability.UpdateNotAvailable)
                {
                    SetStatus(BaseText.UpdateNone);
                    isAvaiable?.Invoke(false);
                }
                else if (updateAvailability == UpdateAvailability.Unknown)
                {
                    SetStatus(BaseText.UpdateNone);
                    isAvaiable?.Invoke(false);
                }
                else if (updateAvailability == UpdateAvailability.DeveloperTriggeredUpdateInProgress)
                {
                    SetStatus(BaseText.UpdateInProgress);
                    isAvaiable?.Invoke(false);
                }
                else
                {
                    updateButton.interactable = true;
                    SetStatus(BaseText.UpdateNew);
                    isAvaiable?.Invoke(true);
                }
            }
            else
            {
                SetStatus(BaseText.UpdateCheckFailed);
                Debug.LogError(TAG + "ERROR: " + "UpdateInfoResull NULL");
                isAvaiable?.Invoke(false);
            }
        }
        else
        {
            SetStatus(BaseText.UpdateCheckFailed);
            Debug.LogError(TAG + "GetAppUpdateInfo ERROR: " + updateInfo.Error.ToString()); // Log appUpdateInfoOperation.Error.
            isAvaiable?.Invoke(false);
        }
#endif
    }

    public IEnumerator DOShow(Action<string> onUpdateError, bool forceUpdate)
    {
        AnalyticsManager.LogEvent("iau_show");
        OnUpdateError = onUpdateError;
        isForced = forceUpdate;
        updateButton.interactable = true;   // CheckForUpdate leaves it off when no update is offered
        laterButton.interactable = true;
        laterButton.gameObject.SetActive(!forceUpdate);
        BaseTextLabels.AddTo(content);
        content.SetActive(true);
        yield return new WaitForEndOfFrame();
        while (content.activeSelf)
            yield return null;
    }

    public IEnumerator UpdateApp(Action<string> onUpdateError)
    {
        yield return new WaitForEndOfFrame();

#if USE_IN_APP_UPDATE && UNITY_ANDROID
        if (appUpdateManager == null || appUpdateInfo == null)
        {
            onUpdateError?.Invoke("appUpdateManager or appUpdateInfo is NULL");
            Debug.LogError(TAG + "appUpdateManager or appUpdateInfo is NULL");
            yield break;
        }

        AnalyticsManager.LogEvent("iau_update_start");
        SetStatus(BaseText.UpdateStarting);
        Debug.Log(TAG + "StartUpdate");
        // Creates an AppUpdateOptions for an immediate flow that allows asset pack deletion.
        var appUpdateOptions = AppUpdateOptions.ImmediateAppUpdateOptions(allowAssetPackDeletion: true);

        // Creates an AppUpdateRequest that can be used to monitor the requested in-app update flow.
        var startUpdateRequest = appUpdateManager.StartUpdate(
          // The result returned by PlayAsyncOperation.GetResult().
          appUpdateInfo,
          // The AppUpdateOptions created defining the requested in-app update and its parameters.
          appUpdateOptions);

        if (startUpdateRequest == null)
        {
            onUpdateError?.Invoke("Update StartUpdate is NULL");
            Debug.LogError(TAG + "Update StartUpdate is NULL");
            yield break;
        }

        yield return startUpdateRequest;

        while (!startUpdateRequest.IsDone)
        {
            // For flexible flow,the user can continue to use the app while the update downloads in the background. You can implement a progress bar showing the download status during this time.
            BaseTexts.SetText(updateStatus, BaseTexts.Get(BaseText.UpdateDownloading, updateStatus.font, Mathf.RoundToInt(startUpdateRequest.DownloadProgress * 100f)));
            Debug.Log(TAG + "StartUpdate: " + startUpdateRequest.Status.ToString() + " " + startUpdateRequest.DownloadProgress.ToString("#0.0"));
            yield return new WaitForSeconds(0.25f);
        }

        if (startUpdateRequest.Status == AppUpdateStatus.Failed)
        {
            string error = startUpdateRequest?.Error.ToString();
            AnalyticsManager.LogEvent("iau_update_request_" + FirebaseManager.ToSnakeCase(error));
            SetStatus(BaseText.UpdateFailed);
            Debug.LogError(TAG + "UPDATE REQUEST ERROR CODE: " + error); // Log appUpdateInfoOperation.Error.
            yield return new WaitForSeconds(1);
            onUpdateError?.Invoke(error);
            yield break;
        }

        if (appUpdateManager == null)
        {
            onUpdateError?.Invoke("appUpdateManager is NULL");
            Debug.LogError(TAG + "appUpdateManager is NULL");
            yield break;
        }

        SetStatus(BaseText.UpdateInstalling);
        Debug.Log(TAG + "GetUpdateResult");
        // If the update completes successfully, then the app restarts and this line is never reached. If this line is reached, then handle the failure (for example, by logging result.Error or by displaying a message to the user).
        var result = appUpdateManager.CompleteUpdate();

        if (result == null)
        {
            onUpdateError?.Invoke("Update result is NULL");
            Debug.LogError(TAG + "Update result is NULL");
            yield break;
        }

        yield return result;

        if (result.IsSuccessful)
        {
            AnalyticsManager.LogEvent("iau_update_success");
            SetStatus(BaseText.UpdateComplete);
            Debug.Log(TAG + "SUCCESS");
            yield return new WaitForSeconds(1);
            onUpdateError?.Invoke(null);
        }
        else
        {
            string error = result?.Error.ToString();
            AnalyticsManager.LogEvent("iau_update_" + FirebaseManager.ToSnakeCase(error));
            SetStatus(BaseText.UpdateFailed);
            Debug.LogError(TAG + "ERROR: " + error); // Log appUpdateInfoOperation.Error.
            yield return new WaitForSeconds(1);
            onUpdateError?.Invoke(error);
        }
#else
        Debug.LogWarning(TAG + "NOT SUPPORT PLATFORM");
        onUpdateError?.Invoke("Not support platform");
        yield break;
#endif


    }

    private void OnDestroy()
    {
        StopAllCoroutines();
    }
}
