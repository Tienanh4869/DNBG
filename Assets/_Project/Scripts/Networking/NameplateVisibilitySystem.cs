using System;
using System.Collections.Generic;
using DeathNoteBR.Core;
using DeathNoteBR.Player;
using Unity.Netcode;
using UnityEngine;

namespace DeathNoteBR.Networking
{
    public struct VisibleNameplateData : INetworkSerializable
    {
        public ulong TargetNetworkObjectId;
        public string Alias;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref TargetNetworkObjectId);
            if (serializer.IsWriter && Alias == null) Alias = string.Empty;
            serializer.SerializeValue(ref Alias);
        }
    }

    /// <summary>
    /// Server-authoritative Line-of-Sight (LoS) nameplate visibility system.
    /// Nameplate aliases are only ever sent to Note User clients when in range and unoccluded.
    /// </summary>
    public class NameplateVisibilitySystem : NetworkBehaviour
    {
        public static NameplateVisibilitySystem Instance { get; private set; }

        [SerializeField] private LayerMask occlusionMask = ~0;
        [SerializeField] private float defaultRange = 18f;
        [SerializeField] private float checkInterval = 0.1f;

        public event Action<VisibleNameplateData[]> OnVisibleNameplatesUpdated;

        private float _timer;
        private readonly List<VisibleNameplateData> _scratchList = new();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Update()
        {
            if (!IsServer) return;
            if (MatchManager.Instance == null || MatchManager.Instance.CurrentPhase.Value != MatchPhase.Playing)
                return;

            float interval = MatchManager.Instance.Config != null
                ? MatchManager.Instance.Config.nameplateCheckInterval
                : checkInterval;

            _timer += Time.deltaTime;
            if (_timer < interval) return;
            _timer = 0f;

            EvaluateAllNoteUsersServer();
        }

        private void EvaluateAllNoteUsersServer()
        {
            IReadOnlyList<PlayerNetworkState> players = MatchManager.Instance.GetRegisteredPlayers();
            float range = MatchManager.Instance.Config != null
                ? MatchManager.Instance.Config.nameplateBaseRange
                : defaultRange;
            float rangeSq = range * range;

            foreach (PlayerNetworkState observer in players)
            {
                if (observer == null || !observer.IsAlive.Value || observer.ServerRole != PlayerRole.NoteUser)
                    continue;

                _scratchList.Clear();
                Vector3 eyePos = observer.EyePoint.position;

                foreach (PlayerNetworkState target in players)
                {
                    if (target == null || !target.IsAlive.Value || target.ServerRole != PlayerRole.Human)
                        continue;

                    // Hidden when crouching inside foliage/smoke
                    if (target.IsHiddenInCover.Value && target.IsCrouching.Value)
                        continue;

                    Vector3 targetPos = target.NameplateAnchor.position;
                    Vector3 delta = targetPos - eyePos;
                    if (delta.sqrMagnitude > rangeSq)
                        continue;

                    // Require target to be in front of observer (flat XZ forward ~155 deg cone)
                    Vector3 flatForward = new Vector3(observer.transform.forward.x, 0f, observer.transform.forward.z).normalized;
                    Vector3 flatDelta = new Vector3(delta.x, 0f, delta.z).normalized;
                    if (flatForward.sqrMagnitude > 0.01f && flatDelta.sqrMagnitude > 0.01f && Vector3.Dot(flatForward, flatDelta) < 0.2f)
                        continue;

                    if (Physics.Linecast(eyePos, targetPos, out RaycastHit hit, occlusionMask, QueryTriggerInteraction.Ignore))
                    {
                        // Occluded unless the raycast hit the target's own collider
                        if (!hit.transform.IsChildOf(target.transform))
                            continue;
                    }

                    _scratchList.Add(new VisibleNameplateData
                    {
                        TargetNetworkObjectId = target.NetworkObjectId,
                        Alias = target.ServerAlias ?? string.Empty
                    });
                }

                if (observer.IsBot.Value) continue;

                var rpcParams = new ClientRpcParams
                {
                    Send = new ClientRpcSendParams
                    {
                        TargetClientIds = new[] { observer.OwnerClientId }
                    }
                };
                ReceiveVisibleNameplatesClientRpc(_scratchList.ToArray(), rpcParams);
            }
        }

        [ClientRpc]
        private void ReceiveVisibleNameplatesClientRpc(VisibleNameplateData[] visibleTargets, ClientRpcParams rpcParams = default)
        {
            OnVisibleNameplatesUpdated?.Invoke(visibleTargets);
        }
    }
}
