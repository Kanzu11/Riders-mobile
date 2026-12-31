using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace RidersMobile.Player
{
    [Serializable]
    public class MapModeBestRecord
    {
        public string key;
        public int bestScore;
        public int bestCombo;
        public float bestTimeSeconds;
        public int runsCompleted;
    }

    [Serializable]
    public class BestRunDatabase
    {
        public List<MapModeBestRecord> records = new List<MapModeBestRecord>();
    }

    public static class RunRecordManager
    {
        private const string PlayerPrefsKey = "RidersMobile_BestRuns_JSON";
        private const string FileName = "riders_best_runs.json";

        private static BestRunDatabase database;

        private static string SaveFilePath => Path.Combine(Application.persistentDataPath, FileName);

        private static string BuildKey(MapId map, GameMode mode)
        {
            return $"{map}_{mode}";
        }

        private static void EnsureLoaded()
        {
            if (database != null)
            {
                return;
            }

            string json = PlayerPrefs.GetString(PlayerPrefsKey, string.Empty);

            if (string.IsNullOrEmpty(json))
            {
                try
                {
                    if (File.Exists(SaveFilePath))
                    {
                        json = File.ReadAllText(SaveFilePath);
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[RunRecordManager] Failed to read JSON backup: {ex.Message}");
                }
            }

            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    database = JsonUtility.FromJson<BestRunDatabase>(json);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[RunRecordManager] Failed to parse saved runs JSON: {ex.Message}");
                }
            }

            if (database == null)
            {
                database = new BestRunDatabase();
            }

            if (database.records == null)
            {
                database.records = new List<MapModeBestRecord>();
            }
        }

        private static void Save()
        {
            if (database == null)
            {
                return;
            }

            string json = JsonUtility.ToJson(database, true);

            PlayerPrefs.SetString(PlayerPrefsKey, json);
            PlayerPrefs.Save();

            try
            {
                string dir = Path.GetDirectoryName(SaveFilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                File.WriteAllText(SaveFilePath, json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RunRecordManager] Failed to write JSON backup: {ex.Message}");
            }
        }

        public static MapModeBestRecord GetRecord(MapId map, GameMode mode)
        {
            EnsureLoaded();
            string key = BuildKey(map, mode);

            for (int i = 0; i < database.records.Count; i++)
            {
                if (database.records[i] != null && database.records[i].key == key)
                {
                    return database.records[i];
                }
            }

            MapModeBestRecord created = new MapModeBestRecord
            {
                key = key,
                bestScore = 0,
                bestCombo = 1,
                bestTimeSeconds = 0f,
                runsCompleted = 0
            };
            database.records.Add(created);
            return created;
        }

        public static bool SubmitScoreAndCombo(MapId map, GameMode mode, int score, int maxCombo)
        {
            MapModeBestRecord rec = GetRecord(map, mode);
            bool improvedScore = false;
            bool dirty = false;

            if (score > rec.bestScore)
            {
                rec.bestScore = score;
                improvedScore = true;
                dirty = true;
            }

            if (maxCombo > rec.bestCombo)
            {
                rec.bestCombo = maxCombo;
                dirty = true;
            }

            if (dirty)
            {
                Save();
            }

            return improvedScore;
        }

        public static bool SubmitCompletedRun(
            MapId map,
            GameMode mode,
            int finalScore,
            int maxCombo,
            float elapsedSeconds,
            out bool isNewBestScore,
            out bool isNewBestTime)
        {
            MapModeBestRecord rec = GetRecord(map, mode);
            isNewBestScore = false;
            isNewBestTime = false;

            if (finalScore > rec.bestScore)
            {
                rec.bestScore = finalScore;
                isNewBestScore = true;
            }

            if (maxCombo > rec.bestCombo)
            {
                rec.bestCombo = maxCombo;
            }

            if (elapsedSeconds > 0.1f && (rec.bestTimeSeconds <= 0f || elapsedSeconds < rec.bestTimeSeconds))
            {
                rec.bestTimeSeconds = elapsedSeconds;
                isNewBestTime = true;
            }

            rec.runsCompleted++;
            Save();
            return isNewBestScore || isNewBestTime;
        }

        public static string FormatTime(float seconds)
        {
            if (seconds <= 0f)
            {
                return "--:--.--";
            }

            int totalMinutes = Mathf.FloorToInt(seconds / 60f);
            float remaining = seconds - totalMinutes * 60f;
            int secs = Mathf.FloorToInt(remaining);
            int hundredths = Mathf.FloorToInt((remaining - secs) * 100f);
            return $"{totalMinutes:00}:{secs:00}.{hundredths:00}";
        }
    }
}
