using System;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using GoogleMobileAds.Api;
using GoogleMobileAds.Common;
using GoogleMobileAds.Ump.Api;
#endif

namespace Zhuzbai.Platformer
{
    internal sealed class AdService : MonoBehaviour
    {
        private const string PriorFullscreenKey = "Zhuzbai.HasShownFullscreenAd";
        internal const double InterstitialInterval = 180;
        internal static AdService Instance { get; private set; }
        private double lastFullscreen = double.NegativeInfinity;
        private bool fullscreen;
        private bool wantsBanner;
        internal float BannerHeight { get; private set; }
        internal bool RewardAvailable =>
#if UNITY_ANDROID && !UNITY_EDITOR
            CanRequest && !fullscreen && rewarded != null && rewarded.CanShowAd();
#else
            false;
#endif
        internal bool PrivacyOptionsRequired =>
#if UNITY_ANDROID && !UNITY_EDITOR
            privacyOptionsRequired;
#else
            false;
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create()
        {
            if (Instance != null) return;
            var root = new GameObject("Advertising");
            DontDestroyOnLoad(root);
            Instance = root.AddComponent<AdService>();
            // A fresh process has no trusted monotonic elapsed time from its previous
            // run. Conservatively wait the full interval after relaunch.
            if (PlayerPrefs.GetInt(PriorFullscreenKey, 0) != 0)
                Instance.lastFullscreen = Time.realtimeSinceStartupAsDouble;
        }

        internal void SetBannerAllowed(bool allowed)
        {
            wantsBanner = allowed;
#if UNITY_ANDROID && !UNITY_EDITOR
            UpdateBanner();
#endif
        }

        internal void ShowInterstitial(Action continueTransition)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (CanRequest && !fullscreen && interstitial != null && interstitial.CanShowAd() &&
                Time.realtimeSinceStartupAsDouble - lastFullscreen >= InterstitialInterval)
            {
                var ad = interstitial;
                interstitial = null;
                BeginFullscreen();
                bool completed = false;
                void Finish()
                {
                    if (completed) return;
                    completed = true;
                    ad.Destroy();
                    EndFullscreen();
                    continueTransition();
                }
                ad.OnAdFullScreenContentOpened += () => OnMainThread(RecordFullscreen);
                ad.OnAdFullScreenContentClosed += () => OnMainThread(() =>
                {
                    if (!completed) RecordFullscreen();
                    Finish();
                });
                ad.OnAdFullScreenContentFailed += _ => OnMainThread(Finish);
                try { ad.Show(); }
                catch (Exception error) { Debug.LogWarning(error.Message); Finish(); }
                return;
            }
#endif
            continueTransition();
        }

        internal bool ShowRewarded(Action<bool> completed)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!RewardAvailable) return false;
            var ad = rewarded;
            rewarded = null;
            BeginFullscreen();
            bool finished = false;
            bool earned = false;
            void Finish(bool closed)
            {
                if (finished) return;
                finished = true;
                ad.Destroy();
                EndFullscreen();
                completed(closed && earned);
            }
            ad.OnAdFullScreenContentOpened += () => OnMainThread(RecordFullscreen);
            ad.OnAdFullScreenContentClosed += () => OnMainThread(() =>
            {
                if (!finished) RecordFullscreen();
                Finish(true);
            });
            ad.OnAdFullScreenContentFailed += _ => OnMainThread(() => Finish(false));
            try { ad.Show(_ => OnMainThread(() => { if (!finished) earned = true; })); }
            catch (Exception error) { Debug.LogWarning(error.Message); Finish(false); }
            return true;
#else
            return false;
#endif
        }

        internal void ShowPrivacyOptions()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (fullscreen || !PrivacyOptionsRequired) return;
            fullscreen = true;
            DropInventory();
            ConsentForm.ShowPrivacyOptionsForm(error => OnMainThread(() =>
            {
                fullscreen = false;
                if (error != null) Debug.LogWarning("Privacy options: " + error.Message);
                RefreshConsent();
            }));
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private const string BannerId = "ca-app-pub-3940256099942544/6300978111";
        private const string InterstitialId = "ca-app-pub-3940256099942544/1033173712";
        private const string RewardedId = "ca-app-pub-3940256099942544/5224354917";
        private bool initializationStarted;
        private bool initialized;
        private bool canRequest;
        private bool privacyOptionsRequired;
        private int inventoryGeneration;
        private double nextRewardedLoad;
        private double nextInterstitialLoad;
        private double nextBannerLoad;
        private double inventoryExpiresAt;
        private bool loadingRewarded;
        private bool loadingInterstitial;
        private bool bannerLoaded;
        private RewardedAd rewarded;
        private InterstitialAd interstitial;
        private BannerView banner;
        private bool CanRequest => canRequest;

        private static void OnMainThread(Action action) => MobileAdsEventExecutor.ExecuteInUpdate(action);

        private void Start()
        {
            // UMP completes before MobileAds.Initialize, so its callbacks need a
            // main-thread queue that is already running.
            MobileAdsEventExecutor.Initialize();
            ConsentInformation.Update(new ConsentRequestParameters(), error => OnMainThread(() =>
            {
                if (error != null)
                {
                    Debug.LogWarning("Consent update: " + error.Message);
                    RefreshConsent();
                    return;
                }
                ConsentForm.LoadAndShowConsentFormIfRequired(formError => OnMainThread(() =>
                {
                    if (formError != null) Debug.LogWarning("Consent form: " + formError.Message);
                    RefreshConsent();
                }));
            }));
        }

        private void RefreshConsent()
        {
            canRequest = ConsentInformation.CanRequestAds();
            privacyOptionsRequired = ConsentInformation.PrivacyOptionsRequirementStatus ==
                GoogleMobileAds.Ump.Api.PrivacyOptionsRequirementStatus.Required;
            if (!CanRequest) { DropInventory(); return; }
            if (initializationStarted) return;
            initializationStarted = true;
            MobileAds.Initialize(status => OnMainThread(() => initialized = status != null));
        }

        private void Update()
        {
            if (!initialized || !CanRequest || fullscreen) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (now >= inventoryExpiresAt)
            {
                DropInventory();
                inventoryExpiresAt = now + 3300;
            }
            LoadFullscreen(now);
            UpdateBanner();
        }

        private void LoadFullscreen(double now)
        {
            int generation = inventoryGeneration;
            if (rewarded == null && !loadingRewarded && now >= nextRewardedLoad)
            {
                loadingRewarded = true;
                RewardedAd.Load(RewardedId, new AdRequest(), (ad, error) => OnMainThread(() =>
                {
                    if (generation != inventoryGeneration || !CanRequest) { ad?.Destroy(); return; }
                    loadingRewarded = false;
                    nextRewardedLoad = Time.realtimeSinceStartupAsDouble + 30;
                    if (error == null) rewarded = ad;
                    else ad?.Destroy();
                }));
            }
            if (interstitial == null && !loadingInterstitial && now >= nextInterstitialLoad)
            {
                loadingInterstitial = true;
                InterstitialAd.Load(InterstitialId, new AdRequest(), (ad, error) => OnMainThread(() =>
                {
                    if (generation != inventoryGeneration || !CanRequest) { ad?.Destroy(); return; }
                    loadingInterstitial = false;
                    nextInterstitialLoad = Time.realtimeSinceStartupAsDouble + 30;
                    if (error == null) interstitial = ad;
                    else ad?.Destroy();
                }));
            }
        }

        private void UpdateBanner()
        {
            if (!wantsBanner || !CanRequest || fullscreen || !initialized)
            {
                if (bannerLoaded && BannerHeight > 0) banner.Hide();
                BannerHeight = 0;
                return;
            }
            if (banner == null)
            {
                if (Time.realtimeSinceStartupAsDouble < nextBannerLoad) return;
                banner = new BannerView(BannerId, AdSize.Banner, AdPosition.Bottom);
                var request = banner;
                banner.OnBannerAdLoaded += () => OnMainThread(() =>
                {
                    if (banner != request) return;
                    bannerLoaded = true;
                    banner.Hide();
                    UpdateBanner();
                });
                banner.OnBannerAdLoadFailed += _ => OnMainThread(() =>
                {
                    if (banner != request) return;
                    ClearBanner();
                    nextBannerLoad = Time.realtimeSinceStartupAsDouble + 30;
                });
                banner.OnAdFullScreenContentOpened += () => OnMainThread(RecordFullscreen);
                banner.OnAdFullScreenContentClosed += () => OnMainThread(RecordFullscreen);
                banner.LoadAd(new AdRequest());
                banner.Hide();
                return;
            }
            if (!bannerLoaded) return;
            float height = banner.GetHeightInPixels();
            float width = banner.GetWidthInPixels();
            Rect safe = Screen.safeArea;
            bool fits = width > 0 && height > 0 && width <= safe.width && height <= safe.height * 0.18f &&
                (Screen.width - width) * 0.5f >= safe.xMin &&
                (Screen.width + width) * 0.5f <= safe.xMax && safe.yMin <= 1;
            if (fits && BannerHeight == 0) banner.Show();
            if (!fits && BannerHeight > 0) banner.Hide();
            BannerHeight = fits ? height : 0;
        }

        private void ClearBanner()
        {
            var old = banner;
            banner = null;
            bannerLoaded = false;
            BannerHeight = 0;
            old?.Destroy();
        }

        private void DropInventory()
        {
            inventoryGeneration++;
            loadingRewarded = loadingInterstitial = false;
            rewarded?.Destroy();
            rewarded = null;
            interstitial?.Destroy();
            interstitial = null;
            ClearBanner();
        }

        private void BeginFullscreen()
        {
            fullscreen = true;
            RecordFullscreen();
            UpdateBanner();
        }

        private void RecordFullscreen()
        {
            lastFullscreen = Time.realtimeSinceStartupAsDouble;
            PlayerPrefs.SetInt(PriorFullscreenKey, 1);
            PlayerPrefs.Save();
        }

        private void EndFullscreen()
        {
            fullscreen = false;
            UpdateBanner();
        }

        private void OnDestroy() => DropInventory();
#endif
    }
}
