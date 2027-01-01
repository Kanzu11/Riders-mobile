using System.Collections;
using RidersMobile.Player;
using RidersMobile.World;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RidersMobile.UI
{
    public class LoadingScreenOverlay : MonoBehaviour
    {
        public static LoadingScreenOverlay Instance { get; private set; }

        [Header("UI Elements")]
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private GameObject rootPanel;
        [SerializeField] private Image progressBarFill;
        [SerializeField] private Text titleText;
        [SerializeField] private Text statusText;
        [SerializeField] private Text tipText;
        [SerializeField] private RectTransform spinnerIcon;

        [Header("Behavior")]
        [SerializeField] private bool waitForWorldStreamerOnStart;
        [SerializeField] private float fadeOutDuration = 0.35f;

        private static readonly string[] ProTips =
        {
            "TIP: Switch between Bike & Hoverboard mid-air for instant slow-mo trick combos.",
            "TIP: Clean landings perpendicular to the slope trigger a massive downhill speed boost.",
            "TIP: Ride past the valley finish bowl to enter the infinite procedural mountain descent!",
            "TIP: Hold BOOST + steer in mid-air to pull off superman & board-grab stunts.",
            "TIP: Adjust Motion Blur & Graphics Quality (Ultra / High / Performance) in Settings."
        };

        private float displayedProgress;
        private bool isTransitioning;

        public void Configure(
            CanvasGroup group,
            GameObject root,
            Image fill,
            Text title,
            Text status,
            Text tip,
            RectTransform spinner,
            bool waitOnWorldStart)
        {
            canvasGroup = group;
            rootPanel = root;
            progressBarFill = fill;
            titleText = title;
            statusText = status;
            tipText = tip;
            spinnerIcon = spinner;
            waitForWorldStreamerOnStart = waitOnWorldStart;
        }

        private void Awake()
        {
            Instance = this;
            if (rootPanel == null) rootPanel = gameObject;
            if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        }

        private void Start()
        {
            if (waitForWorldStreamerOnStart)
            {
                ShowImmediate(GameSessionConfig.GetMapDisplayName(GameSessionConfig.SelectedMap), "STREAMING TERRAIN & SHADERS...");
                StartCoroutine(WaitForWorldStreamerReady());
            }
            else
            {
                HideImmediate();
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (spinnerIcon != null && rootPanel != null && rootPanel.activeSelf)
            {
                spinnerIcon.Rotate(0f, 0f, -220f * Time.unscaledDeltaTime);
            }
        }

        public void BeginSceneTransition(string sceneName, MapId targetMap)
        {
            if (isTransitioning) return;
            isTransitioning = true;
            ShowImmediate(GameSessionConfig.GetMapDisplayName(targetMap), "LOADING MOUNTAIN WORLD...");
            StartCoroutine(LoadSceneAsyncRoutine(sceneName));
        }

        private IEnumerator LoadSceneAsyncRoutine(string sceneName)
        {
            yield return null;
            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            if (op == null)
            {
                isTransitioning = false;
                yield break;
            }

            op.allowSceneActivation = false;
            float elapsed = 0f;

            while (!op.isDone)
            {
                elapsed += Time.unscaledDeltaTime;
                float target = Mathf.Clamp01(op.progress / 0.9f) * 0.92f;
                displayedProgress = Mathf.MoveTowards(displayedProgress, target, Time.unscaledDeltaTime * 1.4f);
                SetProgress(displayedProgress);

                if (op.progress >= 0.9f && elapsed >= 0.45f)
                {
                    SetStatus("PREPARING RIDER & GEAR...");
                    SetProgress(0.95f);
                    op.allowSceneActivation = true;
                }
                yield return null;
            }
        }

        private IEnumerator WaitForWorldStreamerReady()
        {
            displayedProgress = 0.72f;
            SetProgress(displayedProgress);

            float elapsed = 0f;
            const float timeout = 12f;
            while (elapsed < timeout)
            {
                WorldStreamer ws = WorldStreamer.Instance;
                if (ws != null && ws.IsInitialLoadComplete)
                {
                    break;
                }
                elapsed += Time.unscaledDeltaTime;
                displayedProgress = Mathf.MoveTowards(displayedProgress, 0.96f, Time.unscaledDeltaTime * 0.25f);
                SetProgress(displayedProgress);
                yield return null;
            }

            SetProgress(1f);
            SetStatus("READY TO DROP IN!");
            yield return new WaitForSecondsRealtime(0.18f);

            float fade = 0f;
            while (fade < fadeOutDuration)
            {
                fade += Time.unscaledDeltaTime;
                if (canvasGroup != null)
                {
                    canvasGroup.alpha = 1f - Mathf.Clamp01(fade / Mathf.Max(0.01f, fadeOutDuration));
                }
                yield return null;
            }

            HideImmediate();
        }

        private void ShowImmediate(string mapName, string status)
        {
            displayedProgress = 0.05f;
            if (rootPanel != null) rootPanel.SetActive(true);
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.blocksRaycasts = true;
                canvasGroup.interactable = true;
            }
            if (titleText != null) titleText.text = mapName;
            if (tipText != null) tipText.text = ProTips[Random.Range(0, ProTips.Length)];
            SetStatus(status);
            SetProgress(displayedProgress);
        }

        private void HideImmediate()
        {
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.blocksRaycasts = false;
                canvasGroup.interactable = false;
            }
            if (rootPanel != null) rootPanel.SetActive(false);
        }

        private void SetStatus(string status)
        {
            if (statusText != null) statusText.text = status;
        }

        private void SetProgress(float value)
        {
            if (progressBarFill != null)
            {
                progressBarFill.fillAmount = Mathf.Clamp01(value);
            }
        }
    }
}
