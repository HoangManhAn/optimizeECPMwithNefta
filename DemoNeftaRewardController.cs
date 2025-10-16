using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using NeftaCustomAdapter;
using UnityEngine;

namespace Nefta
{
    public class DemoNeftaRewardedController : MonoBehaviour
    {
#if UNITY_IOS
        private const string DynamicAdUnitId = "";
        private const string DefaultAdUnitId = "";
#else // UNITY_ANDROID
        private const string DynamicAdUnitId = "";
        private const string DefaultAdUnitId = "";
#endif
        private const int TimeoutInSeconds = 5;

        private class AdRequest
        {
            public double? Revenue;
        }

        private AdRequest _dynamicAdRequest;
        private AdInsight _dynamicInsight;
        private int _consecutiveDynamicAdFails;
        private AdRequest _defaultAdRequest;

        private Queue<string> _statusQueue;

        private static Action<bool> _actionRewarded;
        
        public void Init()
        {
            _statusQueue = new Queue<string>();
            
            MaxSdkCallbacks.Rewarded.OnAdLoadedEvent += OnAdLoadedEvent;
            MaxSdkCallbacks.Rewarded.OnAdLoadFailedEvent += OnAdFailedEvent;
            MaxSdkCallbacks.Rewarded.OnAdDisplayFailedEvent += OnAdDisplayFailedEvent;
            MaxSdkCallbacks.Rewarded.OnAdDisplayedEvent += OnAdDisplayedEvent;
            MaxSdkCallbacks.Rewarded.OnAdClickedEvent += OnAdClickedEvent;
            MaxSdkCallbacks.Rewarded.OnAdHiddenEvent += OnAdHideEvent;
            MaxSdkCallbacks.Rewarded.OnAdReceivedRewardEvent += OnAdReceivedRewardEvent;
            MaxSdkCallbacks.Rewarded.OnAdRevenuePaidEvent += OnAdRevenuePaidEvent;

            StartLoading();
        }

        public void TryShowReward(Action<bool> actionDone)
        {
            _actionRewarded = actionDone;
            
            bool isShown = false;
            if (_dynamicAdRequest != null && _dynamicAdRequest.Revenue.HasValue)
            {
                if (_defaultAdRequest != null && _defaultAdRequest.Revenue.HasValue &&
                    _defaultAdRequest.Revenue > _dynamicAdRequest.Revenue)
                {
                    isShown = TryShowDefault();
                }
                if (!isShown)
                {
                    isShown = TryShowDynamic();
                }
            }
            if (!isShown && _defaultAdRequest != null && _defaultAdRequest.Revenue >= 0)
            {
                TryShowDefault();
            }
        }

        public bool IsRewardedAdReady()
        {
            return (MaxSdk.IsRewardedAdReady(DynamicAdUnitId) && _dynamicAdRequest is { Revenue: not null })
                   || (MaxSdk.IsRewardedAdReady(DefaultAdUnitId) && _defaultAdRequest is { Revenue: not null });
        }
        
        private void StartLoading()
        {
            if (_dynamicAdRequest == null)
            {
                GetInsightsAndLoad(null);   
            }
            if (_defaultAdRequest == null)
            {
                LoadDefault();   
            }
        }

        private void GetInsightsAndLoad(AdInsight previousInsight)
        {
            _dynamicAdRequest = new AdRequest();
            NeftaAdapterEvents.GetInsights(Insights.Rewarded, previousInsight, LoadWithInsights, TimeoutInSeconds);
        }
        
        private void LoadWithInsights(Insights insights)
        {
            _dynamicInsight = insights._rewarded;
            if (_dynamicInsight != null)
            {
                var bidFloor = _dynamicInsight._floorPrice.ToString(CultureInfo.InvariantCulture);
                
                SetStatus($"Loading Dynamic Rewarded with floor: {bidFloor}");
                MaxSdk.SetRewardedAdExtraParameter(DynamicAdUnitId, "disable_auto_retries", "true");
                MaxSdk.SetRewardedAdExtraParameter(DynamicAdUnitId, "jC7Fp", bidFloor);
                MaxSdk.LoadRewardedAd(DynamicAdUnitId);
                
                NeftaAdapterEvents.OnExternalMediationRequest(NeftaAdapterEvents.AdType.Rewarded, DynamicAdUnitId, _dynamicInsight);
            }
            // else
            // {
            //     _dynamicAdRequest = null;
            // }
        }

        private void LoadDefault()
        {
            _defaultAdRequest = new AdRequest();
            SetStatus("Loading Default Rewarded");
            MaxSdk.LoadRewardedAd(DefaultAdUnitId);
            NeftaAdapterEvents.OnExternalMediationRequest(NeftaAdapterEvents.AdType.Rewarded, DefaultAdUnitId);
        }
        
        private void OnAdFailedEvent(string adUnitId, MaxSdkBase.ErrorInfo errorInfo)
        {
            NeftaAdapterEvents.OnExternalMediationRequestFailed(adUnitId, errorInfo);
            if (adUnitId == DynamicAdUnitId)
            {
                SetStatus($"Load failed Dynamic {adUnitId}: {errorInfo}");
                
                _consecutiveDynamicAdFails++;
                StartCoroutine(RetryGetInsightsAndLoad());
            }
            else
            {
                SetStatus($"Load failed Default {adUnitId}: {errorInfo}");

                _defaultAdRequest = null;
                LoadDefault();
            }
            
            if (_actionRewarded != null)
            {
                _actionRewarded.Invoke(false);
                _actionRewarded = null;
            }
        }
        
        private IEnumerator RetryGetInsightsAndLoad()
        {
            // As per MAX recommendations;
            // retry with exponentially higher delays up to 64s for ad Units with disabled auto retry.
            // In case you would like to customize fill rate / revenue please contact our customer support.
            yield return new WaitForSeconds(new [] { 0, 2, 4, 8, 16, 32, 64 }[Math.Min(_consecutiveDynamicAdFails, 6)]);
            GetInsightsAndLoad(_dynamicInsight);
        }
        
        private void OnAdLoadedEvent(string adUnitId, MaxSdkBase.AdInfo adInfo)
        {
            NeftaAdapterEvents.OnExternalMediationRequestLoaded(adInfo);
            if (adUnitId == DynamicAdUnitId)
            {
                SetStatus($"Loaded Dynamic {adUnitId} at: {adInfo.Revenue}");

                _consecutiveDynamicAdFails = 0;
                _dynamicAdRequest.Revenue = adInfo.Revenue;
            }
            else
            {
                SetStatus($"Loaded Default {adUnitId} at: {adInfo.Revenue}");
                
                _defaultAdRequest.Revenue = adInfo.Revenue;
            }
        }
        
        private void OnAdClickedEvent(string adUnitId, MaxSdkBase.AdInfo adInfo)
        {
            NeftaAdapterEvents.OnExternalMediationClick(adUnitId, adInfo);
            SetStatus("OnAdClickedEvent");
        }
        
        private bool TryShowDynamic()
        {
            var isShown = false;
            if (MaxSdk.IsRewardedAdReady(DynamicAdUnitId))
            {
                SetStatus("Showing Dynamic Rewarded");
                MaxSdk.ShowRewardedAd(DynamicAdUnitId);
                isShown = true;
            }
            _dynamicAdRequest = null;
            return isShown;
        }
        
        private bool TryShowDefault()
        {
            var isShown = false;
            if (MaxSdk.IsRewardedAdReady(DefaultAdUnitId))
            {
                SetStatus("Showing Default Rewarded");
                MaxSdk.ShowRewardedAd(DefaultAdUnitId);
                isShown = true;
            }
            _defaultAdRequest = null;
            return isShown;
        }
        
        private void OnAdDisplayFailedEvent(string adUnitId, MaxSdkBase.ErrorInfo errorInfo, MaxSdkBase.AdInfo adInfo)
        {
            SetStatus("OnAdDisplayFailedEvent");
            _actionRewarded?.Invoke(false);
            _actionRewarded = null;
        }
        
        private void OnAdDisplayedEvent(string adUnitId, MaxSdkBase.AdInfo adInfo)
        {
            SetStatus("OnAdDisplayedEvent");
        }
        
        private void OnAdHideEvent(string adUnitId, MaxSdkBase.AdInfo adInfo)
        {
            SetStatus("OnAdHideEvent");
            // start new load cycle
            if (_actionRewarded != null)
            {
                StartCoroutine(WaitCheckNullActionRewardedAfterHidden());
            }
            StartLoading();   
        }
        
        private void OnAdReceivedRewardEvent(string adUnitId, MaxSdkBase.Reward reward, MaxSdkBase.AdInfo adInfo)
        {
            SetStatus("OnAdReceivedRewardEvent");
            _actionRewarded?.Invoke(true);
            _actionRewarded = null;
            
        }
        
        private void OnAdRevenuePaidEvent(string adUnitId, MaxSdkBase.AdInfo adInfo)
        {
            SetStatus($"OnAdRevenuePaidEvent {adInfo.Revenue}");
            
            try
            {
                //Log revenue : Firebase, Adjust, AppsFlyer, ...
            }
            catch (System.Exception e)
            {
                Debug.LogError(e);
            }
        }
        
        private void SetStatus(string status)
        {
            lock (_statusQueue)
            {
                _statusQueue.Enqueue(status);
            }
        }

        private IEnumerator WaitCheckNullActionRewardedAfterHidden()
        {
            yield return new WaitForSeconds(0.5f);
            _actionRewarded?.Invoke(false);
            _actionRewarded = null;
        }
        
        private void Update()
        {
            if (_statusQueue == null)
            {
                return;
            }
            
            lock (_statusQueue)
            {
                while (_statusQueue.Count > 0)
                {
                    var status = _statusQueue.Dequeue();
                    Debug.Log($"NeftaPluginMAX Rewarded: {status}");
                }
            }
        }
    }
}