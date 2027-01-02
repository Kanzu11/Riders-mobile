using System;
using System.Collections.Generic;
using RidersMobile.Player;
using UnityEngine;

namespace RidersMobile.World
{
    public class CheckpointSystem : MonoBehaviour
    {
        public static CheckpointSystem Instance { get; private set; }

        [Header("References")]
        [SerializeField] private WorldStreamer worldStreamer;
        [SerializeField] private TrickSystem trickSystem;
        [SerializeField] private Rigidbody playerRb;

        [Header("Course Settings")]
        [SerializeField] private int expectedTotalCheckpoints = 8;

        public GameMode ActiveMode => GameSessionConfig.SelectedMode;
        public int ClearedCount => clearedIndices.Count;
        public int NextCheckpointIndex { get; private set; }
        public int TotalCheckpoints => expectedTotalCheckpoints;
        public bool IsTimerRunning { get; private set; }
        public bool IsRunCompleted { get; private set; }
        public float ElapsedTimeSeconds { get; private set; }
        public int LastMassRushRank { get; private set; } = 1;

        public Vector3 GetNextGatePosition(out bool found)
        {
            if (activeGates.TryGetValue(NextCheckpointIndex, out CheckpointGate target) && target != null)
            {
                found = true;
                return target.transform.position;
            }
            foreach (KeyValuePair<int, CheckpointGate> pair in activeGates)
            {
                if (pair.Value != null && !clearedIndices.Contains(pair.Key))
                {
                    found = true;
                    return pair.Value.transform.position;
                }
            }
            found = false;
            return Vector3.zero;
        }

        public event Action<int, int, float> OnCheckpointCleared;
        public event Action OnRunResetToPeak;
        public event Action<float> OnRunCompleted;

        private readonly Dictionary<int, CheckpointGate> activeGates = new Dictionary<int, CheckpointGate>();
        private readonly HashSet<int> clearedIndices = new HashSet<int>();
        private Vector3 startPosition;
        private bool hasRecordedStartPos;
        private bool trickSubscribed;

        public void Configure(WorldStreamer streamer, TrickSystem tricks, Rigidbody rb, int totalCheckpoints = 8)
        {
            worldStreamer = streamer;
            trickSystem = tricks;
            playerRb = rb;
            expectedTotalCheckpoints = Mathf.Max(1, totalCheckpoints);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;

            if (worldStreamer == null) worldStreamer = FindFirstObjectByType<WorldStreamer>();
            if (trickSystem == null) trickSystem = FindFirstObjectByType<TrickSystem>();
            if (playerRb == null && trickSystem != null) playerRb = trickSystem.GetComponent<Rigidbody>();
        }

        private void OnEnable()
        {
            SubscribeTrickEvents();
        }

        private void Start()
        {
            SubscribeTrickEvents();
            ResetRunState(startTimerImmediately: false);

            // Register any gates already present in static scenes (e.g., PrototypeMountain)
            CheckpointGate[] existing = FindObjectsByType<CheckpointGate>(FindObjectsSortMode.None);
            for (int i = 0; i < existing.Length; i++)
            {
                RegisterGate(existing[i]);
            }

            if (playerRb != null)
            {
                startPosition = playerRb.position;
                hasRecordedStartPos = true;
            }
        }

        private void OnDisable()
        {
            UnsubscribeTrickEvents();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void SubscribeTrickEvents()
        {
            if (trickSubscribed || trickSystem == null)
            {
                return;
            }

            trickSystem.OnSummitReset += HandleExternalSummitReset;
            trickSubscribed = true;
        }

        private void UnsubscribeTrickEvents()
        {
            if (!trickSubscribed || trickSystem == null)
            {
                trickSubscribed = false;
                return;
            }

            trickSystem.OnSummitReset -= HandleExternalSummitReset;
            trickSubscribed = false;
        }

        private void HandleExternalSummitReset()
        {
            ResetRunState(startTimerImmediately: false);
            OnRunResetToPeak?.Invoke();
        }

        public void RegisterGate(CheckpointGate gate)
        {
            if (gate == null)
            {
                return;
            }

            activeGates[gate.CheckpointIndex] = gate;
            UpdateGateVisual(gate);
        }

        public void UnregisterGate(CheckpointGate gate)
        {
            if (gate == null)
            {
                return;
            }

            if (activeGates.TryGetValue(gate.CheckpointIndex, out CheckpointGate current) && current == gate)
            {
                activeGates.Remove(gate.CheckpointIndex);
            }
        }

        private void Update()
        {
            bool timedMode = ActiveMode == GameMode.TimeTrial || ActiveMode == GameMode.MassRush;
            if (timedMode && !IsRunCompleted && !IsTimerRunning && playerRb != null)
            {
                if (!hasRecordedStartPos)
                {
                    startPosition = playerRb.position;
                    hasRecordedStartPos = true;
                }
                else if (Vector3.Distance(playerRb.position, startPosition) > 2.5f)
                {
                    IsTimerRunning = true;
                }
            }

            if (IsTimerRunning && !IsRunCompleted)
            {
                ElapsedTimeSeconds += Time.deltaTime;
            }
        }

        public void NotifyGateCrossed(CheckpointGate gate)
        {
            if (gate == null)
            {
                return;
            }

            int idx = gate.CheckpointIndex;
            bool sequentialMode = ActiveMode == GameMode.TimeTrial || ActiveMode == GameMode.MassRush;

            if (sequentialMode)
            {
                if (IsRunCompleted)
                {
                    return;
                }

                if (gate.IsStartGate && !IsTimerRunning)
                {
                    IsTimerRunning = true;
                    ElapsedTimeSeconds = 0f;
                }

                if (idx >= NextCheckpointIndex && !clearedIndices.Contains(idx))
                {
                    clearedIndices.Add(idx);
                    NextCheckpointIndex = idx + 1;

                    if (trickSystem != null)
                    {
                        trickSystem.SetSafeCheckpoint(gate.RespawnPosition, gate.RespawnRotation);
                    }

                    RefreshAllGateVisuals();
                    OnCheckpointCleared?.Invoke(idx, expectedTotalCheckpoints, ElapsedTimeSeconds);

                    if (gate.IsFinishGate)
                    {
                        IsRunCompleted = true;
                        IsTimerRunning = false;
                        if (ActiveMode == GameMode.MassRush)
                        {
                            LastMassRushRank = AIRivalRidersManager.Instance != null
                                ? AIRivalRidersManager.Instance.GetPlayerRaceRank()
                                : 1;
                            CareerProgressionManager.Instance?.ReportMassRushFinish(LastMassRushRank);
                        }
                        OnRunCompleted?.Invoke(ElapsedTimeSeconds);
                    }
                }
            }
            else
            {
                // Free-Roam: allow clearing checkpoints in any order for exploration & flow
                if (!clearedIndices.Contains(idx))
                {
                    clearedIndices.Add(idx);
                    NextCheckpointIndex = Mathf.Max(NextCheckpointIndex, idx + 1);

                    if (trickSystem != null)
                    {
                        trickSystem.SetSafeCheckpoint(gate.RespawnPosition, gate.RespawnRotation);
                    }

                    RefreshAllGateVisuals();
                    OnCheckpointCleared?.Invoke(idx, expectedTotalCheckpoints, ElapsedTimeSeconds);

                    if (gate.IsFinishGate && !IsRunCompleted)
                    {
                        IsRunCompleted = true;
                        OnRunCompleted?.Invoke(ElapsedTimeSeconds);
                    }
                }
            }
        }

        public void TeleportToPeak()
        {
            ResetRunState(startTimerImmediately: false);

            if (worldStreamer != null)
            {
                worldStreamer.TeleportPlayerToPeak();
            }
            else if (trickSystem != null)
            {
                // Unsubscribe briefly so HandleExternalSummitReset does not double-fire OnRunResetToPeak
                UnsubscribeTrickEvents();
                trickSystem.RespawnAtSummit();
                SubscribeTrickEvents();
            }

            if (playerRb != null)
            {
                startPosition = playerRb.position;
                hasRecordedStartPos = true;
            }

            OnRunResetToPeak?.Invoke();
        }

        private void ResetRunState(bool startTimerImmediately)
        {
            clearedIndices.Clear();
            NextCheckpointIndex = 0;
            ElapsedTimeSeconds = 0f;
            IsRunCompleted = false;
            IsTimerRunning = startTimerImmediately;
            RefreshAllGateVisuals();
        }

        private void RefreshAllGateVisuals()
        {
            foreach (KeyValuePair<int, CheckpointGate> pair in activeGates)
            {
                if (pair.Value != null)
                {
                    UpdateGateVisual(pair.Value);
                }
            }
        }

        private void UpdateGateVisual(CheckpointGate gate)
        {
            if (clearedIndices.Contains(gate.CheckpointIndex))
            {
                gate.SetVisualState(GateVisualState.Cleared);
            }
            else if (gate.CheckpointIndex == NextCheckpointIndex)
            {
                gate.SetVisualState(GateVisualState.NextTarget);
            }
            else
            {
                gate.SetVisualState(GateVisualState.Idle);
            }
        }
    }
}
