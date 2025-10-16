using NeftaCustomAdapter;
using UnityEngine;

public class DemoAdsController : MonoBehaviour
{
	
#if UNITY_IOS
        private const string NeftaId = "";

        private readonly string[] _adUnits = new string[] {
            // interstitials
            "abcdef0123456789",
            // rewarded
            "abcdef0123456789"
        };
        
        [DllImport("__Internal")]
        private static extern void CheckTrackingPermission();
#else // UNITY_ANDROID
	private const string NeftaId = "";

	private readonly string[] _adUnits = new string[] {
		// interstitials
		"abcdef0123456789", // Your key dynamic
		// rewarded
		"abcdef0123456789"  // Your key dynamic
	};
#endif
	
	[SerializeField] private DemoNeftaInterstitialController _interstitial;
	[SerializeField] private DemoNeftaRewardedController _rewarded;
	
	private float _stateTime;
	private bool _permissionChecked;

	private void Awake()
	{

		NeftaAdapterEvents.EnableLogging(true);
		NeftaAdapterEvents.SetExtraParameter(NeftaAdapterEvents.ExtParams.TestGroup, "split-unity-max");
		//NeftaAdapterEvents.SetExtraParameter("param1", "arg2");
		NeftaAdapterEvents.Init(NeftaId);
		
#if UNITY_EDITOR || !UNITY_IOS
		_stateTime = 1f; // skip IDFA check
#endif
	}
	
	private void Update()
	{
		if (!_permissionChecked)
		{
			_stateTime += Time.deltaTime;
			if (_stateTime > 1f)
			{
				_permissionChecked = true;
#if !UNITY_EDITOR && UNITY_IOS
                    CheckTrackingPermission();
#endif
				InitAds();
			}
		}
	}
	private void InitAds()
	{
		MaxSdkCallbacks.OnSdkInitializedEvent += sdkConfiguration =>
		{
			Debug.Log("MAX SDK Initialized");
			_interstitial.Init();
			_rewarded.Init();
		};


		MaxSdk.SetVerboseLogging(true);
		MaxSdk.SetExtraParameter("disable_b2b_ad_unit_ids", string.Join(",", _adUnits));

		
		MaxSdk.InitializeSdk();
	}

	public void ShowInter(Action actionDone)
	{
		if(_interstitial.IsInterstitialReady)
			_interstitial.TryShowInterstitial(actionDone, position);
		else
			actionDone?.Invoke();
    }

	public void ShowReward(Action<bool> actionDone)
	{
        if (_rewarded.IsRewardedAdReady())
        {
            _rewarded.TryShowReward(actionDone);
        }
    }


}
