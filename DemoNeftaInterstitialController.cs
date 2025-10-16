using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using NeftaCustomAdapter;
using UnityEngine;

public class DemoNeftaInterstitialController : MonoBehaviour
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
            public int TrackingStartTime;
        }
    
        private AdRequest _dynamicAdRequest;
        private AdInsight _dynamicInsight;
        private int _consecutiveDynamicAdFails;
        private AdRequest _defaultAdRequest;
        private Queue<string> _statusQueue;
        private static Action _actionFullAds;
        
        
        public void Init()
        {
            _statusQueue = new Queue<string>();
            
            MaxSdkCallbacks.Interstitial.OnAdLoadedEvent += OnAdLoadedEvent;
            MaxSdkCallbacks.Interstitial.OnAdLoadFailedEvent += OnAdFailedEvent;
            MaxSdkCallbacks.Interstitial.OnAdDisplayedEvent += OnShowEvent;
            MaxSdkCallbacks.Interstitial.OnAdDisplayFailedEvent += OnAdDisplayFailedEvent;
            MaxSdkCallbacks.Interstitial.OnAdHiddenEvent += OnAdHiddenEvent;
            MaxSdkCallbacks.Interstitial.OnAdRevenuePaidEvent += OnRevenuePaidEvent;
            MaxSdkCallbacks.Interstitial.OnAdClickedEvent += OnAdClickEvent;
            
            StartLoading();
        }
        
        public void TryShowInterstitial(Action actionDone)
        {
            _actionFullAds = actionDone;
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
            if (!isShown && _defaultAdRequest != null && _defaultAdRequest.Revenue.HasValue)
            {
                TryShowDefault();
            }
        }
        
        public bool IsInterstitialReady()
        {
            return (MaxSdk.IsInterstitialReady(DynamicAdUnitId) && _dynamicAdRequest is { Revenue: not null } )
                   || (MaxSdk.IsInterstitialReady(DefaultAdUnitId) && _defaultAdRequest is { Revenue: not null });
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
        private bool TryShowDynamic()
        {
            var isShown = false;
            if (MaxSdk.IsInterstitialReady(DynamicAdUnitId))
            {
                SetStatus("Showing Dynamic Interstitial");
                MaxSdk.ShowInterstitial(DynamicAdUnitId);
                isShown = true;
            }
            _dynamicAdRequest = null;
            return isShown;
        }
        private bool TryShowDefault()
        {
            var isShown = false;
            if (MaxSdk.IsInterstitialReady(DefaultAdUnitId))
            {
                SetStatus("Showing Default Interstitial");
                MaxSdk.ShowInterstitial(DefaultAdUnitId);
                isShown = true;
            }
            _defaultAdRequest = null;
            return isShown;
        }
        private void GetInsightsAndLoad(AdInsight previousInsight)
        {
            _dynamicAdRequest = new AdRequest();
            NeftaAdapterEvents.GetInsights(Insights.Interstitial, previousInsight, LoadWithInsights, TimeoutInSeconds);
        }
        private void LoadWithInsights(Insights insights)
        {
            _dynamicInsight = insights._interstitial;
            if (_dynamicInsight != null)
            {
                _dynamicAdRequest.TrackingStartTime = (int)Time.time;
                var bidFloor = _dynamicInsight._floorPrice.ToString(CultureInfo.InvariantCulture);
                
                SetStatus($"Loading Dynamic Interstitial with floor: {bidFloor}");
                MaxSdk.SetInterstitialExtraParameter(DynamicAdUnitId, "disable_auto_retries", "true");
                MaxSdk.SetInterstitialExtraParameter(DynamicAdUnitId, "jC7Fp", bidFloor);
                MaxSdk.LoadInterstitial(DynamicAdUnitId);

                NeftaAdapterEvents.OnExternalMediationRequest(NeftaAdapterEvents.AdType.Interstitial, DynamicAdUnitId, _dynamicInsight);
            }
            else
            {
                _dynamicAdRequest = null;
            }
        }
        private void LoadDefault()
        {
            _defaultAdRequest = new AdRequest();
            _defaultAdRequest.TrackingStartTime = (int)Time.time;
            SetStatus("Loading Default Interstitial");
            MaxSdk.LoadInterstitial(DefaultAdUnitId);
            NeftaAdapterEvents.OnExternalMediationRequest(NeftaAdapterEvents.AdType.Interstitial, DefaultAdUnitId);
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
        }
        private IEnumerator RetryGetInsightsAndLoad()
        {
            // As per MAX recommendations, retry with exponentially higher delays up to 64s
            // In case you would like to customize fill rate / revenue please contact our customer support
            yield return new WaitForSeconds(new [] { 0, 2, 4, 8, 16, 32, 64 }[Math.Min(_consecutiveDynamicAdFails, 6)]);
            GetInsightsAndLoad(_dynamicInsight);
        }
        private void OnAdLoadedEvent(string adUnitId, MaxSdkBase.AdInfo adInfo)
        {
            NeftaAdapterEvents.OnExternalMediationRequestLoaded(adInfo);
            int timeLoadAds = 0;
            if (adUnitId == DynamicAdUnitId)
            {
                SetStatus($"Loaded Dynamic {adUnitId} at: {adInfo.Revenue}");

                _consecutiveDynamicAdFails = 0;
                _dynamicAdRequest.Revenue = adInfo.Revenue;
                
                timeLoadAds = (int)Time.time - _dynamicAdRequest.TrackingStartTime;
            }
            else
            {
                SetStatus($"Loaded Default {adUnitId} at: {adInfo.Revenue}");
                
                _defaultAdRequest.Revenue = adInfo.Revenue;
                timeLoadAds = (int)Time.time - _defaultAdRequest.TrackingStartTime; 
            }
            
            Debug.Log("Time to load interstitial: " + timeLoadAds + " seconds");
        }
        private void OnAdClickEvent(string adUnitId, MaxSdkBase.AdInfo adInfo)
        {
            NeftaAdapterEvents.OnExternalMediationClick(adUnitId, adInfo);
            SetStatus($"On Ad clicked {adUnitId}");
          
        }
        private void OnShowEvent(string adUnitId, MaxSdkBase.AdInfo adInfo)
        {
            SetStatus("OnShowEvent");
        }
        
        private void OnAdDisplayFailedEvent(string adUnitId, MaxSdkBase.ErrorInfo errorInfo, MaxSdkBase.AdInfo adInfo)
        {
            SetStatus("OnAdDisplayFailedEvent");
            
            _actionFullAds?.Invoke();
            _actionFullAds = null;
        }
        
        private void OnAdHiddenEvent(string adUnitId, MaxSdkBase.AdInfo adInfo)
        {
            SetStatus("OnAdHiddenEvent");
            // start new load cycle
            StartLoading();   
            _actionFullAds?.Invoke();
            _actionFullAds = null;
        }
        private void OnRevenuePaidEvent(string adUnitId, MaxSdkBase.AdInfo adInfo)
        {
            SetStatus($"OnRevenuePaidEvent {adInfo.Revenue}");
            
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
            lock(_statusQueue)
            {
                _statusQueue.Enqueue(status);
            }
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
                    Debug.Log($"NeftaPluginMAX Interstitial: {status}");
                }
            }
        }
    }