using System;
using DeathNoteBR.Core;
using DeathNoteBR.NoteUser;
using Unity.Netcode;
using UnityEngine;

namespace DeathNoteBR.Player
{
    /// <summary>
    /// Holds replicated player health/status and server-authoritative secret role & alias.
    /// Role and Alias are never broadcast to all clients; only the owning client receives their own role.
    /// </summary>
    public class PlayerNetworkState : NetworkBehaviour
    {
        [Header("Stats")]
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private Transform nameplateAnchor;
        [SerializeField] private Transform eyePoint;

        public NetworkVariable<bool> IsAlive { get; } = new(
            true,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkVariable<float> Health { get; } = new(
            100f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkVariable<bool> IsCrouching { get; } = new(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Owner);

        public NetworkVariable<bool> IsWritingInNotebook { get; } = new(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkVariable<bool> IsHiddenInCover { get; } = new(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkVariable<bool> IsBot { get; } = new(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        // Server-only fields (never replicated to other clients)
        public PlayerRole ServerRole { get; private set; } = PlayerRole.Unassigned;
        public string ServerAlias { get; private set; } = string.Empty;

        // Owner-only local state
        public PlayerRole LocalRole { get; private set; } = PlayerRole.Unassigned;
        public string LocalAlias { get; private set; } = string.Empty;

        public Transform NameplateAnchor => nameplateAnchor != null ? nameplateAnchor : transform;
        public Transform EyePoint => eyePoint != null ? eyePoint : transform;

        public event Action<PlayerRole, string> OnLocalRoleAssigned;
        public event Action<bool> OnAliveChanged;
        public event Action<float> OnHeartbeatWarning;
        public event Action<DeathCauseType> OnDeathNoteEliminated;
        public event Action<ulong> OnDamagedServer;

        public override void OnNetworkSpawn()
        {
            IsAlive.OnValueChanged += HandleAliveChanged;

            if (MatchManager.Instance != null)
            {
                MatchManager.Instance.RegisterPlayer(this);
            }

            if (IsServer)
            {
                Health.Value = maxHealth;
                IsAlive.Value = true;
                IsWritingInNotebook.Value = false;
                IsHiddenInCover.Value = false;
            }
        }

        public override void OnNetworkDespawn()
        {
            IsAlive.OnValueChanged -= HandleAliveChanged;

            if (MatchManager.Instance != null)
            {
                MatchManager.Instance.UnregisterPlayer(this);
            }
        }

        public void InitializeForMatchServer(PlayerRole role, string alias)
        {
            if (!IsServer) return;

            ServerRole = role;
            ServerAlias = alias;
            Health.Value = maxHealth;
            IsAlive.Value = true;
            IsWritingInNotebook.Value = false;
            IsHiddenInCover.Value = false;

            if (!IsBot.Value)
            {
                var targetParams = new ClientRpcParams
                {
                    Send = new ClientRpcSendParams
                    {
                        TargetClientIds = new[] { OwnerClientId }
                    }
                };
                ReceiveSecretRoleClientRpc(role, alias ?? string.Empty, targetParams);
            }
        }

        public void TeleportServer(Vector3 position, Quaternion rotation)
        {
            if (!IsServer) return;
            ApplyTeleport(position, rotation);
            if (!IsBot.Value)
            {
                var targetParams = new ClientRpcParams
                {
                    Send = new ClientRpcSendParams
                    {
                        TargetClientIds = new[] { OwnerClientId }
                    }
                };
                TeleportClientRpc(position, rotation, targetParams);
            }
        }

        [ClientRpc]
        private void TeleportClientRpc(Vector3 position, Quaternion rotation, ClientRpcParams rpcParams = default)
        {
            ApplyTeleport(position, rotation);
        }

        private void ApplyTeleport(Vector3 position, Quaternion rotation)
        {
            var cc = GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            if (cc != null) cc.enabled = true;
        }

        [ClientRpc]
        private void ReceiveSecretRoleClientRpc(PlayerRole role, string alias, ClientRpcParams rpcParams = default)
        {
            LocalRole = role;
            LocalAlias = alias;
            OnLocalRoleAssigned?.Invoke(role, alias);
        }

        public void TakeDamageServer(float damage, ulong attackerClientId)
        {
            if (!IsServer || !IsAlive.Value || damage <= 0f) return;

            Health.Value = Mathf.Max(0f, Health.Value - damage);
            OnDamagedServer?.Invoke(attackerClientId);
            if (Health.Value <= 0f)
            {
                EliminateServer("Gunshot");
            }
        }

        public void EliminateByDeathNoteServer(DeathCauseType cause)
        {
            if (!IsServer || !IsAlive.Value) return;

            DeathCauseInfo info = DeathNoteCauses.Get(cause);
            Vector3 deathPos = transform.position;
            EliminateServer(info.ReasonLabel);

            PlayDeathNoteEffectClientRpc(deathPos, (byte)cause);

            if (!IsBot.Value)
            {
                var targetParams = new ClientRpcParams
                {
                    Send = new ClientRpcSendParams
                    {
                        TargetClientIds = new[] { OwnerClientId }
                    }
                };
                ShowDeathCauseScreenClientRpc((byte)cause, targetParams);
            }
        }

        [ClientRpc]
        private void PlayDeathNoteEffectClientRpc(Vector3 deathPos, byte causeId)
        {
            DeathNoteCauses.SpawnWorldVfx(this, deathPos, (DeathCauseType)causeId);
        }

        [ClientRpc]
        private void ShowDeathCauseScreenClientRpc(byte causeId, ClientRpcParams rpcParams = default)
        {
            OnDeathNoteEliminated?.Invoke((DeathCauseType)causeId);
        }

        public void EliminateServer(string reason)
        {
            if (!IsServer || !IsAlive.Value) return;

            Health.Value = 0f;
            IsAlive.Value = false;
            IsWritingInNotebook.Value = false;

            Debug.Log($"[PlayerNetworkState] Client {OwnerClientId} ({ServerRole}) eliminated: {reason}");
            MatchManager.Instance?.NotifyPlayerEliminatedServer(this, reason);
        }

        public void SendHeartbeatWarningServer(float delaySeconds)
        {
            if (!IsServer || !IsAlive.Value) return;

            var targetParams = new ClientRpcParams
            {
                Send = new ClientRpcSendParams
                {
                    TargetClientIds = new[] { OwnerClientId }
                }
            };
            TriggerHeartbeatWarningClientRpc(delaySeconds, targetParams);
        }

        [ClientRpc]
        private void TriggerHeartbeatWarningClientRpc(float delaySeconds, ClientRpcParams rpcParams = default)
        {
            OnHeartbeatWarning?.Invoke(delaySeconds);
        }

        public void SetWritingStateServer(bool isWriting)
        {
            if (!IsServer) return;
            IsWritingInNotebook.Value = isWriting;
        }

        public void SetCrouchingServer(bool isCrouching)
        {
            if (!IsServer || !IsBot.Value) return;
            IsCrouching.Value = isCrouching;
        }

        public void SetBotServer(bool isBot)
        {
            if (!IsServer) return;
            IsBot.Value = isBot;
        }

        private void HandleAliveChanged(bool previous, bool next)
        {
            OnAliveChanged?.Invoke(next);
        }
    }
}
