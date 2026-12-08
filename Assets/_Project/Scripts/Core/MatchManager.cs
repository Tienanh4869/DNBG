using System;
using System.Collections.Generic;
using DeathNoteBR.Player;
using Unity.Netcode;
using UnityEngine;

namespace DeathNoteBR.Core
{
    /// <summary>
    /// Server-authoritative match state machine, bot spawning, secret role assignment, and win/loss evaluation.
    /// </summary>
    public class MatchManager : NetworkBehaviour
    {
        public static MatchManager Instance { get; private set; }

        [SerializeField] private MatchConfig config;
        [SerializeField] private GameObject botPrefab;
        [SerializeField] private Transform[] spawnPoints;

        public NetworkVariable<MatchPhase> CurrentPhase { get; } = new(
            MatchPhase.Lobby,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkVariable<WinTeam> Winner { get; } = new(
            WinTeam.None,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkVariable<float> RemainingTime { get; } = new(
            0f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkVariable<int> AliveHumansCount { get; } = new(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkVariable<int> AliveNoteUsersCount { get; } = new(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkVariable<BotBehaviorMode> BotMode { get; } = new(
            BotBehaviorMode.Normal,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public MatchConfig Config => config;

        public event Action<MatchPhase> OnPhaseChanged;
        public event Action<WinTeam> OnMatchEnded;
        public event Action<string> OnKillFeedReceived;

        private readonly List<PlayerNetworkState> _registeredPlayers = new();
        private readonly List<NetworkObject> _spawnedBots = new();
        private float _phaseTimer;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public override void OnNetworkSpawn()
        {
            CurrentPhase.OnValueChanged += HandlePhaseChanged;
            Winner.OnValueChanged += HandleWinnerChanged;

            if (IsServer)
            {
                CurrentPhase.Value = MatchPhase.Lobby;
                Winner.Value = WinTeam.None;
                BotMode.Value = config != null ? config.botBehavior : BotBehaviorMode.Normal;
            }
        }

        public override void OnNetworkDespawn()
        {
            CurrentPhase.OnValueChanged -= HandlePhaseChanged;
            Winner.OnValueChanged -= HandleWinnerChanged;
        }

        public void RegisterPlayer(PlayerNetworkState player)
        {
            if (!_registeredPlayers.Contains(player))
            {
                _registeredPlayers.Add(player);
            }
        }

        public void UnregisterPlayer(PlayerNetworkState player)
        {
            _registeredPlayers.Remove(player);
            if (IsServer && CurrentPhase.Value == MatchPhase.Playing)
            {
                EvaluateWinConditionsServer();
            }
        }

        public IReadOnlyList<PlayerNetworkState> GetRegisteredPlayers() => _registeredPlayers;

        private void Update()
        {
            if (!IsServer) return;

            if (CurrentPhase.Value == MatchPhase.RoleAssignment)
            {
                _phaseTimer -= Time.deltaTime;
                if (_phaseTimer <= 0f)
                {
                    CurrentPhase.Value = MatchPhase.Playing;
                    RemainingTime.Value = config != null ? config.matchDurationSeconds : 300f;
                }
            }
            else if (CurrentPhase.Value == MatchPhase.Playing)
            {
                RemainingTime.Value = Mathf.Max(0f, RemainingTime.Value - Time.deltaTime);
                if (RemainingTime.Value <= 0f)
                {
                    EndMatchServer(WinTeam.Humans);
                }
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void CycleBotModeServerRpc()
        {
            BotMode.Value = (BotBehaviorMode)(((int)BotMode.Value + 1) % 3);
        }

        /// <summary>
        /// Called by host/UI button to start the match from Lobby or restart after Ended.
        /// </summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestStartMatchServerRpc(RpcParams rpcParams = default)
        {
            if (CurrentPhase.Value != MatchPhase.Lobby && CurrentPhase.Value != MatchPhase.Ended)
                return;

            int minPlayers = config != null ? config.minPlayersToStart : 1;
            if (_registeredPlayers.Count < minPlayers)
            {
                Debug.LogWarning($"[MatchManager] Need at least {minPlayers} players to start.");
                return;
            }

            StartMatchServer();
        }

        public void StartMatchServer()
        {
            if (!IsServer) return;

            DespawnBotsServer();
            SpawnBotsIfNeededServer();

            Winner.Value = WinTeam.None;
            AssignRolesAndPositionsServer();
            RefreshAliveCountsServer();

            _phaseTimer = config != null ? config.roleRevealSeconds : 3f;
            CurrentPhase.Value = MatchPhase.RoleAssignment;
        }

        private void DespawnBotsServer()
        {
            foreach (NetworkObject bot in _spawnedBots)
            {
                if (bot != null && bot.IsSpawned)
                {
                    bot.Despawn(true);
                }
            }
            _spawnedBots.Clear();
        }

        private void SpawnBotsIfNeededServer()
        {
            if (config == null || !config.fillEmptySlotsWithBots || botPrefab == null) return;

            int needed = Mathf.Max(0, config.targetMatchPlayers - _registeredPlayers.Count);
            for (int i = 0; i < needed; i++)
            {
                Vector3 pos = GetSpawnPosition(i + _registeredPlayers.Count);
                GameObject go = Instantiate(botPrefab, pos, Quaternion.identity);
                var netObj = go.GetComponent<NetworkObject>();
                var state = go.GetComponent<PlayerNetworkState>();
                netObj.Spawn(true);
                state.SetBotServer(true);
                _spawnedBots.Add(netObj);
            }
        }

        private void AssignRolesAndPositionsServer()
        {
            var pool = new List<PlayerNetworkState>(_registeredPlayers);
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }

            int desiredNoteUsers = config != null ? config.noteUserCount : 1;
            int noteUserCount = Mathf.Clamp(desiredNoteUsers, 1, Mathf.Max(1, pool.Count - 1));

            var usedAliases = new HashSet<string>();

            for (int i = 0; i < pool.Count; i++)
            {
                PlayerNetworkState player = pool[i];
                bool isNoteUser = i < noteUserCount;
                PlayerRole role = isNoteUser ? PlayerRole.NoteUser : PlayerRole.Human;
                string alias = isNoteUser ? string.Empty : AliasGenerator.GenerateUniqueAlias(usedAliases);

                player.TeleportServer(GetSpawnPosition(i), Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
                player.InitializeForMatchServer(role, alias);
            }
        }

        private Vector3 GetSpawnPosition(int index)
        {
            if (spawnPoints != null && spawnPoints.Length > 0)
            {
                Transform pt = spawnPoints[index % spawnPoints.Length];
                if (pt != null) return pt.position;
            }

            float angle = index * Mathf.PI * 2f / 8f;
            return new Vector3(Mathf.Cos(angle) * 14f, 1.0f, Mathf.Sin(angle) * 14f);
        }

        public void NotifyPlayerEliminatedServer(PlayerNetworkState eliminated, string reason = "Eliminated")
        {
            if (!IsServer || CurrentPhase.Value != MatchPhase.Playing) return;

            string label = eliminated.ServerRole == PlayerRole.NoteUser
                ? "A Note User"
                : $"Human [{eliminated.ServerAlias}]";
            BroadcastKillFeedClientRpc($"{label} eliminated ({reason})");

            EvaluateWinConditionsServer();
        }

        [ClientRpc]
        private void BroadcastKillFeedClientRpc(string message)
        {
            OnKillFeedReceived?.Invoke(message);
        }

        private void RefreshAliveCountsServer()
        {
            int aliveHumans = 0;
            int aliveNoteUsers = 0;

            foreach (PlayerNetworkState p in _registeredPlayers)
            {
                if (p == null || !p.IsAlive.Value) continue;
                if (p.ServerRole == PlayerRole.Human) aliveHumans++;
                else if (p.ServerRole == PlayerRole.NoteUser) aliveNoteUsers++;
            }

            AliveHumansCount.Value = aliveHumans;
            AliveNoteUsersCount.Value = aliveNoteUsers;
        }

        private void EvaluateWinConditionsServer()
        {
            RefreshAliveCountsServer();

            if (AliveNoteUsersCount.Value == 0)
            {
                EndMatchServer(WinTeam.Humans);
            }
            else if (AliveHumansCount.Value == 0)
            {
                EndMatchServer(WinTeam.NoteUsers);
            }
        }

        private void EndMatchServer(WinTeam winningTeam)
        {
            if (CurrentPhase.Value == MatchPhase.Ended) return;
            Winner.Value = winningTeam;
            CurrentPhase.Value = MatchPhase.Ended;
        }

        private void HandlePhaseChanged(MatchPhase previous, MatchPhase next) => OnPhaseChanged?.Invoke(next);

        private void HandleWinnerChanged(WinTeam previous, WinTeam next)
        {
            if (next != WinTeam.None) OnMatchEnded?.Invoke(next);
        }
    }
}
