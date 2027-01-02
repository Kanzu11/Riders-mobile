using System;
using System.Collections.Generic;
using UnityEngine;

namespace RidersMobile.Player
{
    public enum ContractType
    {
        NearMissSkims = 0,
        JumpDistanceMeters = 1,
        WheelieSeconds = 2,
        RidgeFlareGates = 3,
        FlipsAndWhips = 4,
        MassRushTop3 = 5
    }

    [Serializable]
    public class MountainContract
    {
        public int type;
        public string title;
        public float progress;
        public float target;
        public int xpReward;
        public bool completed;
    }

    [Serializable]
    public class CareerSaveData
    {
        public int totalXP;
        public int selectedLivery;
        public float bestJumpMeters;
        public int bestMassRushRank;
        public int contractsCleared;
        public List<MountainContract> activeContracts = new List<MountainContract>();
    }

    public readonly struct ProLiverySpec
    {
        public readonly string name;
        public readonly int unlockLevel;
        public readonly Color primary;
        public readonly Color secondary;

        public ProLiverySpec(string name, int unlockLevel, Color primary, Color secondary)
        {
            this.name = name;
            this.unlockLevel = unlockLevel;
            this.primary = primary;
            this.secondary = secondary;
        }
    }

    /// <summary>
    /// Persistent XP, 20-level career progression, 3 rotating live Mountain Contracts,
    /// best jump distance record, and 5 unlockable Pro Liveries applied live via
    /// MaterialPropertyBlock (zero material duplication).
    /// </summary>
    public class CareerProgressionManager : MonoBehaviour
    {
        private const string PrefKey = "RidersMobile_Career_v1";
        private const int MaxLevel = 20;
        private const int ActiveContractSlots = 3;

        public static CareerProgressionManager Instance { get; private set; }

        public static readonly ProLiverySpec[] Liveries =
        {
            new ProLiverySpec("RED BULL CRIMSON", 1, new Color(0.95f, 0.18f, 0.14f), new Color(0.12f, 0.15f, 0.22f)),
            new ProLiverySpec("STEALTH CARBON",   2, new Color(0.14f, 0.17f, 0.22f), new Color(0.10f, 0.88f, 1.00f)),
            new ProLiverySpec("MONSTER EMERALD",  3, new Color(0.14f, 0.86f, 0.34f), new Color(0.09f, 0.11f, 0.14f)),
            new ProLiverySpec("GLACIAL ARCTIC",   4, new Color(0.92f, 0.96f, 1.00f), new Color(0.18f, 0.64f, 1.00f)),
            new ProLiverySpec("SOLAR GOLD PRO",   6, new Color(1.00f, 0.74f, 0.14f), new Color(0.10f, 0.14f, 0.24f))
        };

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private CareerSaveData data;
        private bool dirty;
        private float saveCooldown;

        public event Action<string, int> OnContractCompleted;
        public event Action<int, string> OnLevelUp;
        public event Action OnProgressChanged;

        public int TotalXP => data.totalXP;
        public float BestJumpMeters => data.bestJumpMeters;
        public int BestMassRushRank => data.bestMassRushRank;
        public int CurrentLevel => ComputeLevelFromXP(data.totalXP);
        public float LevelProgress01 => ComputeLevelProgress01(data.totalXP);
        public IReadOnlyList<MountainContract> ActiveContracts => data.activeContracts;

        public int SelectedLiveryIndex
        {
            get => Mathf.Clamp(data.selectedLivery, 0, Liveries.Length - 1);
            set
            {
                int clamped = Mathf.Clamp(value, 0, Liveries.Length - 1);
                if (!IsLiveryUnlocked(clamped)) return;
                data.selectedLivery = clamped;
                SaveNow();
                OnProgressChanged?.Invoke();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoBootstrap()
        {
            if (Instance != null) return;
            CareerProgressionManager existing = FindFirstObjectByType<CareerProgressionManager>();
            if (existing != null)
            {
                Instance = existing;
                return;
            }
            GameObject go = new GameObject("CareerProgressionManager");
            Instance = go.AddComponent<CareerProgressionManager>();
            DontDestroyOnLoad(go);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            Load();
            EnsureContracts();
        }

        private void Update()
        {
            if (!dirty) return;
            saveCooldown -= Time.unscaledDeltaTime;
            if (saveCooldown <= 0f)
            {
                SaveNow();
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && dirty) SaveNow();
        }

        private void OnApplicationQuit()
        {
            if (dirty) SaveNow();
        }

        private void Load()
        {
            string raw = PlayerPrefs.GetString(PrefKey, string.Empty);
            if (!string.IsNullOrEmpty(raw))
            {
                try
                {
                    data = JsonUtility.FromJson<CareerSaveData>(raw);
                }
                catch
                {
                    data = null;
                }
            }

            if (data == null)
            {
                data = new CareerSaveData
                {
                    totalXP = 0,
                    selectedLivery = 0,
                    bestJumpMeters = 0f,
                    bestMassRushRank = 0,
                    contractsCleared = 0,
                    activeContracts = new List<MountainContract>()
                };
            }

            if (data.activeContracts == null) data.activeContracts = new List<MountainContract>();
        }

        private void MarkDirty()
        {
            dirty = true;
            if (saveCooldown <= 0f) saveCooldown = 2.5f;
        }

        public void SaveNow()
        {
            dirty = false;
            saveCooldown = 0f;
            try
            {
                PlayerPrefs.SetString(PrefKey, JsonUtility.ToJson(data));
                PlayerPrefs.Save();
            }
            catch
            {
                // Ignore transient PlayerPrefs write errors
            }
        }

        public static int XpThresholdForLevel(int level)
        {
            if (level <= 1) return 0;
            int total = 0;
            for (int l = 2; l <= level; l++)
            {
                total += 750 + (l - 2) * 220;
            }
            return total;
        }

        public static int ComputeLevelFromXP(int xp)
        {
            int lvl = 1;
            while (lvl < MaxLevel && xp >= XpThresholdForLevel(lvl + 1))
            {
                lvl++;
            }
            return lvl;
        }

        public static float ComputeLevelProgress01(int xp)
        {
            int lvl = ComputeLevelFromXP(xp);
            if (lvl >= MaxLevel) return 1f;
            int curBase = XpThresholdForLevel(lvl);
            int nextBase = XpThresholdForLevel(lvl + 1);
            return Mathf.Clamp01((xp - curBase) / Mathf.Max(1f, nextBase - curBase));
        }

        public static string GetRankTitle(int level)
        {
            if (level >= 18) return "MOUNTAIN LEGEND";
            if (level >= 14) return "SUMMIT MASTER";
            if (level >= 10) return "REDLINE ACE";
            if (level >= 7)  return "ENDURO PRO";
            if (level >= 5)  return "RIDGE CARVER";
            if (level >= 3)  return "FREERIDER";
            if (level >= 2)  return "TRAIL RUNNER";
            return "ROOKIE";
        }

        public bool IsLiveryUnlocked(int index)
        {
            if (index < 0 || index >= Liveries.Length) return false;
            return CurrentLevel >= Liveries[index].unlockLevel;
        }

        public int GetLiveryUnlockLevel(int index)
        {
            if (index < 0 || index >= Liveries.Length) return 1;
            return Liveries[index].unlockLevel;
        }

        public string GetLiveryName(int index)
        {
            if (index < 0 || index >= Liveries.Length) return Liveries[0].name;
            return Liveries[index].name;
        }

        public Color GetLiveryPrimaryColor(int index)
        {
            if (index < 0 || index >= Liveries.Length) return Liveries[0].primary;
            return Liveries[index].primary;
        }

        public static void ApplyLiveryToRig(GameObject root, int liveryIndex)
        {
            if (root == null) return;
            int idx = Mathf.Clamp(liveryIndex, 0, Liveries.Length - 1);
            Color primary = Liveries[idx].primary;
            Color secondary = Liveries[idx].secondary;

            MaterialPropertyBlock mpb = new MaterialPropertyBlock();
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                string n = r.gameObject.name;
                if (n.Contains("Tire") || n.Contains("Wheel") || n.Contains("Chain") ||
                    n.Contains("Shadow") || n.Contains("Trail") || n.Contains("VFX") ||
                    n.Contains("Exhaust") || n.Contains("Header") || n.Contains("Sprocket") ||
                    n.Contains("Spring") || n.Contains("Glass") || n.Contains("Disc") ||
                    n.Contains("Fork") || n.Contains("Handlebar") || n.Contains("Spoke"))
                {
                    continue;
                }

                bool isRider = n.Contains("rider") || n.Contains("Rider") || n.Contains("Helmet") || n.Contains("Jacket") || n.Contains("Torso");
                bool isBodywork = n.Contains("Tank") || n.Contains("Fender") || n.Contains("Cowl") ||
                                  n.Contains("Hood") || n.Contains("Frame") || n.Contains("Deck") ||
                                  n.Contains("Board") || n.Contains("Body") || n.Contains("Shroud") ||
                                  n.Contains("Fairing") || n.Contains("Panel") || n.Contains("Hover");

                if (!isRider && !isBodywork)
                {
                    // Check parent chain for rider_character
                    Transform p = r.transform.parent;
                    while (p != null)
                    {
                        if (p.name.Contains("rider_character")) { isRider = true; break; }
                        if (p.name.Contains("Hoverboard") || p.name.Contains("BikeVisual")) { isBodywork = true; break; }
                        p = p.parent;
                    }
                }

                if (!isRider && !isBodywork) continue;

                r.GetPropertyBlock(mpb);
                Color tint = isRider ? Color.Lerp(primary, Color.white, 0.14f)
                                     : (n.Contains("Saddle") || n.Contains("Seat") ? secondary : primary);
                mpb.SetColor(BaseColorId, tint);
                r.SetPropertyBlock(mpb);
            }
        }

        public void AddXP(int amount)
        {
            if (amount <= 0) return;
            int prevLevel = CurrentLevel;
            data.totalXP += amount;
            int newLevel = CurrentLevel;
            MarkDirty();
            OnProgressChanged?.Invoke();

            if (newLevel > prevLevel)
            {
                OnLevelUp?.Invoke(newLevel, GetRankTitle(newLevel));
            }
        }

        public void ReportNearMiss()
        {
            AdvanceContract(ContractType.NearMissSkims, 1f, additive: true);
        }

        /// <summary>Updates personal record & jump contracts; returns true if new PB distance.</summary>
        public bool ReportJumpDistance(float meters)
        {
            if (meters <= 0f) return false;
            bool isRecord = meters > data.bestJumpMeters + 0.1f;
            if (isRecord)
            {
                data.bestJumpMeters = meters;
                MarkDirty();
            }
            AdvanceContract(ContractType.JumpDistanceMeters, meters, additive: false);
            return isRecord;
        }

        public void ReportWheelieTime(float dt)
        {
            if (dt <= 0f) return;
            AdvanceContract(ContractType.WheelieSeconds, dt, additive: true);
        }

        public void ReportFlareGate()
        {
            AdvanceContract(ContractType.RidgeFlareGates, 1f, additive: true);
        }

        public void ReportFlipOrWhip(int count)
        {
            if (count <= 0) return;
            AdvanceContract(ContractType.FlipsAndWhips, count, additive: true);
        }

        public void ReportMassRushFinish(int rank)
        {
            if (rank >= 1 && (data.bestMassRushRank == 0 || rank < data.bestMassRushRank))
            {
                data.bestMassRushRank = rank;
                MarkDirty();
            }
            if (rank >= 1 && rank <= 3)
            {
                AdvanceContract(ContractType.MassRushTop3, 1f, additive: true);
            }
            int bonusXp = rank == 1 ? 650 : (rank == 2 ? 450 : (rank == 3 ? 320 : 180));
            AddXP(bonusXp);
            SaveNow();
        }

        public string GetContractSummaryText()
        {
            EnsureContracts();
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < data.activeContracts.Count; i++)
            {
                MountainContract c = data.activeContracts[i];
                if (i > 0) sb.Append('\n');
                string prog = c.type == (int)ContractType.JumpDistanceMeters
                    ? $"{c.progress:0}/{c.target:0}m"
                    : $"{Mathf.FloorToInt(Mathf.Min(c.progress, c.target))}/{Mathf.RoundToInt(c.target)}";
                sb.Append($"• {c.title}  ({prog})  +{c.xpReward}XP");
            }
            return sb.ToString();
        }

        private void AdvanceContract(ContractType type, float value, bool additive)
        {
            EnsureContracts();
            bool changed = false;
            for (int i = 0; i < data.activeContracts.Count; i++)
            {
                MountainContract c = data.activeContracts[i];
                if (c.completed || c.type != (int)type) continue;

                float next = additive ? c.progress + value : Mathf.Max(c.progress, value);
                if (Mathf.Abs(next - c.progress) > 0.001f)
                {
                    c.progress = Mathf.Min(next, c.target);
                    changed = true;
                }

                if (c.progress >= c.target - 0.01f)
                {
                    c.completed = true;
                    data.contractsCleared++;
                    string title = c.title;
                    int reward = c.xpReward;
                    data.activeContracts[i] = CreateReplacementContract(data.contractsCleared + i + 1);
                    AddXP(reward);
                    OnContractCompleted?.Invoke(title, reward);
                    SaveNow();
                    return;
                }
            }

            if (changed)
            {
                MarkDirty();
                OnProgressChanged?.Invoke();
            }
        }

        private void EnsureContracts()
        {
            while (data.activeContracts.Count < ActiveContractSlots)
            {
                int slotIdx = data.activeContracts.Count;
                data.activeContracts.Add(CreateReplacementContract(data.contractsCleared + slotIdx));
            }
            // Replace any stale completed entries
            for (int i = 0; i < data.activeContracts.Count; i++)
            {
                if (data.activeContracts[i] == null || data.activeContracts[i].completed)
                {
                    data.activeContracts[i] = CreateReplacementContract(data.contractsCleared + i + 3);
                }
            }
        }

        private MountainContract CreateReplacementContract(int seed)
        {
            HashSet<int> usedTypes = new HashSet<int>();
            for (int i = 0; i < data.activeContracts.Count; i++)
            {
                if (data.activeContracts[i] != null && !data.activeContracts[i].completed)
                {
                    usedTypes.Add(data.activeContracts[i].type);
                }
            }

            int pick = Mathf.Abs(seed) % 6;
            for (int tries = 0; tries < 6; tries++)
            {
                int cand = (pick + tries) % 6;
                if (!usedTypes.Contains(cand))
                {
                    pick = cand;
                    break;
                }
            }

            switch ((ContractType)pick)
            {
                case ContractType.NearMissSkims:
                    return new MountainContract { type = pick, title = "5 TREE/RIVAL SKIMS", progress = 0, target = 5, xpReward = 350 };
                case ContractType.JumpDistanceMeters:
                    return new MountainContract { type = pick, title = "CLEAR A 38m JUMP", progress = 0, target = 38, xpReward = 400 };
                case ContractType.WheelieSeconds:
                    return new MountainContract { type = pick, title = "HOLD 3s WHEELIE", progress = 0, target = 3, xpReward = 320 };
                case ContractType.RidgeFlareGates:
                    return new MountainContract { type = pick, title = "HIT 2 FLARE GATES", progress = 0, target = 2, xpReward = 450 };
                case ContractType.FlipsAndWhips:
                    return new MountainContract { type = pick, title = "LAND 3 FLIPS/WHIPS", progress = 0, target = 3, xpReward = 380 };
                default:
                    return new MountainContract { type = pick, title = "TOP-3 MASS RUSH", progress = 0, target = 1, xpReward = 550 };
            }
        }
    }
}
