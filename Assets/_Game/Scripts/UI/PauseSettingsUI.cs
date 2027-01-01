using RidersMobile.Audio;
using RidersMobile.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RidersMobile.UI
{
    public class PauseSettingsUI : MonoBehaviour
    {
        [Header("Modal & Buttons")]
        [SerializeField] private Button openSettingsButton;
        [SerializeField] private GameObject modalOverlayPanel;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button mainMenuButton;

        [Header("Audio Controls")]
        [SerializeField] private Slider volumeSlider;
        [SerializeField] private Text volumeValueText;
        [SerializeField] private Button muteToggleButton;
        [SerializeField] private Text muteToggleLabel;
        [SerializeField] private Image muteToggleImage;

        [Header("Haptics Controls")]
        [SerializeField] private Button hapticsToggleButton;
        [SerializeField] private Text hapticsToggleLabel;
        [SerializeField] private Image hapticsToggleImage;

        [Header("Graphics Quality Controls")]
        [SerializeField] private Button graphicsToggleButton;
        [SerializeField] private Text graphicsToggleLabel;
        [SerializeField] private Image graphicsToggleImage;

        [Header("Behavior")]
        [SerializeField] private bool pauseTimeWhenOpen = true;
        [SerializeField] private Color enabledColor = new Color(0.14f, 0.78f, 0.42f, 0.94f);
        [SerializeField] private Color disabledColor = new Color(0.68f, 0.22f, 0.22f, 0.92f);
        [SerializeField] private Color perfModeColor = new Color(0.92f, 0.52f, 0.14f, 0.94f);

        private bool isOpen;
        private float cachedTimeScale = 1f;

        public void Configure(
            Button openBtn,
            GameObject modalPanel,
            Slider volSlider,
            Text volText,
            Button muteBtn, Text muteTxt, Image muteImg,
            Button hapticsBtn, Text hapticsTxt, Image hapticsImg,
            Button closeBtn,
            Button menuBtn,
            bool pauseTime,
            Button graphicsBtn = null, Text graphicsTxt = null, Image graphicsImg = null)
        {
            openSettingsButton = openBtn;
            modalOverlayPanel = modalPanel;
            volumeSlider = volSlider;
            volumeValueText = volText;
            muteToggleButton = muteBtn;
            muteToggleLabel = muteTxt;
            muteToggleImage = muteImg;
            hapticsToggleButton = hapticsBtn;
            hapticsToggleLabel = hapticsTxt;
            hapticsToggleImage = hapticsImg;
            graphicsToggleButton = graphicsBtn;
            graphicsToggleLabel = graphicsTxt;
            graphicsToggleImage = graphicsImg;
            resumeButton = closeBtn;
            mainMenuButton = menuBtn;
            pauseTimeWhenOpen = pauseTime;
        }

        private void Awake()
        {
            if (openSettingsButton != null) openSettingsButton.onClick.AddListener(TogglePanel);
            if (resumeButton != null) resumeButton.onClick.AddListener(ClosePanel);
            if (mainMenuButton != null) mainMenuButton.onClick.AddListener(GoToMainMenu);
            if (volumeSlider != null) volumeSlider.onValueChanged.AddListener(OnVolumeChanged);
            if (muteToggleButton != null) muteToggleButton.onClick.AddListener(OnMuteClicked);
            if (hapticsToggleButton != null) hapticsToggleButton.onClick.AddListener(OnHapticsClicked);
            if (graphicsToggleButton != null) graphicsToggleButton.onClick.AddListener(OnGraphicsClicked);

            if (modalOverlayPanel != null)
            {
                modalOverlayPanel.SetActive(false);
            }
        }

        private void Start()
        {
            RefreshUI();
        }

        private void OnDestroy()
        {
            if (isOpen && pauseTimeWhenOpen)
            {
                Time.timeScale = 1f;
                Time.fixedDeltaTime = 0.02f;
            }
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                TogglePanel();
            }
        }

        public void TogglePanel()
        {
            if (isOpen)
            {
                ClosePanel();
            }
            else
            {
                OpenPanel();
            }
        }

        public void OpenPanel()
        {
            if (isOpen)
            {
                return;
            }

            isOpen = true;
            if (pauseTimeWhenOpen)
            {
                cachedTimeScale = Time.timeScale > 0.01f ? Time.timeScale : 1f;
                Time.timeScale = 0f;
            }

            if (modalOverlayPanel != null)
            {
                modalOverlayPanel.SetActive(true);
            }

            RefreshUI();
            ProceduralAudioManager.Instance?.PlayUiClick();
        }

        public void ClosePanel()
        {
            if (!isOpen)
            {
                return;
            }

            isOpen = false;
            if (pauseTimeWhenOpen)
            {
                Time.timeScale = cachedTimeScale;
                Time.fixedDeltaTime = 0.02f * Time.timeScale;
            }

            if (modalOverlayPanel != null)
            {
                modalOverlayPanel.SetActive(false);
            }

            ProceduralAudioManager.Instance?.PlayUiClick();
        }

        private void OnVolumeChanged(float value)
        {
            ProceduralAudioManager audio = ProceduralAudioManager.Instance;
            if (audio != null)
            {
                audio.SetMasterVolume(value);
            }

            if (volumeValueText != null)
            {
                volumeValueText.text = $"{Mathf.RoundToInt(value * 100f)}%";
            }
        }

        private void OnMuteClicked()
        {
            ProceduralAudioManager audio = ProceduralAudioManager.Instance;
            if (audio != null)
            {
                audio.ToggleMute();
                audio.PlayUiClick();
            }

            RefreshUI();
        }

        private void OnHapticsClicked()
        {
            HapticsManager haptics = HapticsManager.Instance;
            if (haptics != null)
            {
                haptics.ToggleHaptics();
                if (haptics.HapticsEnabled)
                {
                    haptics.TriggerLightTick();
                }
            }

            ProceduralAudioManager.Instance?.PlayUiClick();
            RefreshUI();
        }

        private void OnGraphicsClicked()
        {
            GraphicsQualityManager gfx = GraphicsQualityManager.Instance;
            if (gfx != null)
            {
                gfx.ToggleQuality();
            }
            else
            {
                int current = PlayerPrefs.GetInt("RidersMobile_HighQualityGraphics", 1);
                PlayerPrefs.SetInt("RidersMobile_HighQualityGraphics", current == 1 ? 0 : 1);
                PlayerPrefs.Save();
            }

            ProceduralAudioManager.Instance?.PlayUiClick();
            RefreshUI();
        }

        private void GoToMainMenu()
        {
            isOpen = false;
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;
            ProceduralAudioManager.Instance?.PlayUiClick();
            SceneManager.LoadScene("MainMenu", LoadSceneMode.Single);
        }

        private void RefreshUI()
        {
            ProceduralAudioManager audio = ProceduralAudioManager.Instance;
            float vol = audio != null ? audio.MasterVolume : PlayerPrefs.GetFloat("RidersMobile_MasterVolume", 0.85f);
            bool muted = audio != null ? audio.IsMuted : PlayerPrefs.GetInt("RidersMobile_AudioMuted", 0) == 1;

            if (volumeSlider != null)
            {
                volumeSlider.SetValueWithoutNotify(vol);
            }

            if (volumeValueText != null)
            {
                volumeValueText.text = $"{Mathf.RoundToInt(vol * 100f)}%";
            }

            if (muteToggleLabel != null)
            {
                muteToggleLabel.text = muted ? "AUDIO: MUTED" : "AUDIO: ON";
            }

            if (muteToggleImage != null)
            {
                muteToggleImage.color = muted ? disabledColor : enabledColor;
            }

            HapticsManager haptics = HapticsManager.Instance;
            bool hapticsOn = haptics != null ? haptics.HapticsEnabled : PlayerPrefs.GetInt("RidersMobile_HapticsEnabled", 1) == 1;

            if (hapticsToggleLabel != null)
            {
                hapticsToggleLabel.text = hapticsOn ? "HAPTICS: ON" : "HAPTICS: OFF";
            }

            if (hapticsToggleImage != null)
            {
                hapticsToggleImage.color = hapticsOn ? enabledColor : disabledColor;
            }

            GraphicsQualityManager gfx = GraphicsQualityManager.Instance;
            bool highQuality = gfx != null ? gfx.IsHighQuality : PlayerPrefs.GetInt("RidersMobile_HighQualityGraphics", 1) == 1;

            if (graphicsToggleLabel != null)
            {
                graphicsToggleLabel.text = highQuality ? "GRAPHICS: HIGH (SSAO)" : "GRAPHICS: PERFORMANCE";
            }

            if (graphicsToggleImage != null)
            {
                graphicsToggleImage.color = highQuality ? enabledColor : perfModeColor;
            }
        }
    }
}
