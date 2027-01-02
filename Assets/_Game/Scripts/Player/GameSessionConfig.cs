using UnityEngine;

namespace RidersMobile.Player
{
    public enum MapId
    {
        AlpinePeaks = 0,
        RedCanyon = 1,
        PineValley = 2
    }

    public enum GameMode
    {
        FreeRoam = 0,
        TimeTrial = 1,
        MassRush = 2
    }

    public static class GameSessionConfig
    {
        private const string PrefSelectedMap = "RidersMobile_SelectedMap";
        private const string PrefSelectedMode = "RidersMobile_SelectedMode";
        private const string PrefSelectedGear = "RidersMobile_SelectedGear";
        private const string PrefSelectedRider = "RidersMobile_SelectedRider";

        private static bool initialized;
        private static MapId selectedMap = MapId.AlpinePeaks;
        private static GameMode selectedMode = GameMode.FreeRoam;
        private static GearType selectedStartingGear = GearType.DirtMoto;
        private static int selectedRiderIndex;

        public static int SelectedRiderIndex
        {
            get
            {
                EnsureInitialized();
                return selectedRiderIndex;
            }
            set
            {
                EnsureInitialized();
                selectedRiderIndex = Mathf.Clamp(value, 0, 3);
                PlayerPrefs.SetInt(PrefSelectedRider, selectedRiderIndex);
                PlayerPrefs.Save();
            }
        }

        public static string GetRiderDisplayName(int index)
        {
            switch (Mathf.Clamp(index, 0, 3))
            {
                case 1: return "MICHELLE (MIXAMO)";
                case 2: return "VANGUARD (MIXAMO)";
                case 3: return "CYBER X-BOT (MIXAMO)";
                default: return "PRO FREERIDER";
            }
        }

        public static MapId SelectedMap
        {
            get
            {
                EnsureInitialized();
                return selectedMap;
            }
            set
            {
                EnsureInitialized();
                selectedMap = value;
                PlayerPrefs.SetInt(PrefSelectedMap, (int)value);
                PlayerPrefs.Save();
            }
        }

        public static GameMode SelectedMode
        {
            get
            {
                EnsureInitialized();
                return selectedMode;
            }
            set
            {
                EnsureInitialized();
                selectedMode = value;
                PlayerPrefs.SetInt(PrefSelectedMode, (int)value);
                PlayerPrefs.Save();
            }
        }

        public static GearType SelectedStartingGear
        {
            get
            {
                EnsureInitialized();
                return selectedStartingGear;
            }
            set
            {
                EnsureInitialized();
                selectedStartingGear = value;
                PlayerPrefs.SetInt(PrefSelectedGear, (int)value);
                PlayerPrefs.Save();
            }
        }

        private static void EnsureInitialized()
        {
            if (initialized)
            {
                return;
            }

            selectedMap = (MapId)Mathf.Clamp(PlayerPrefs.GetInt(PrefSelectedMap, 0), 0, 2);
            selectedMode = (GameMode)Mathf.Clamp(PlayerPrefs.GetInt(PrefSelectedMode, 0), 0, 2);
            selectedStartingGear = (GearType)Mathf.Clamp(PlayerPrefs.GetInt(PrefSelectedGear, (int)GearType.DirtMoto), 0, 3);
            selectedRiderIndex = Mathf.Clamp(PlayerPrefs.GetInt(PrefSelectedRider, 0), 0, 3);
            initialized = true;
        }

        public static string GetMapDisplayName(MapId mapId)
        {
            switch (mapId)
            {
                case MapId.AlpinePeaks: return "ALPINE PEAKS";
                case MapId.RedCanyon: return "RED CANYON";
                case MapId.PineValley: return "PINE VALLEY";
                default: return "ALPINE PEAKS";
            }
        }

        public static string GetMapScenePrefix(MapId mapId)
        {
            switch (mapId)
            {
                case MapId.AlpinePeaks: return "AlpinePeaks";
                case MapId.RedCanyon: return "RedCanyon";
                case MapId.PineValley: return "PineValley";
                default: return "AlpinePeaks";
            }
        }

        public static string GetModeDisplayName(GameMode mode)
        {
            switch (mode)
            {
                case GameMode.TimeTrial: return "TIME-TRIAL";
                case GameMode.MassRush: return "MASS RUSH";
                default: return "FREE-ROAM";
            }
        }

        public static string GetGearDisplayName(GearType gear)
        {
            switch (gear)
            {
                case GearType.DirtMoto: return "ENDURO MOTO";
                case GearType.TrailATV: return "4x4 QUAD ATV";
                case GearType.Hoverboard: return "PRO HOVERBOARD";
                default: return "CARBON DH BIKE";
            }
        }
    }
}
