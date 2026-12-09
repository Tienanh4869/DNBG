using System;
using System.Collections;
using System.Collections.Generic;
using DeathNoteBR.Core;
using DeathNoteBR.Player;
using Unity.Netcode;
using UnityEngine;

namespace DeathNoteBR.NoteUser
{
    /// <summary>
    /// Server-authoritative Notebook kill validator, pen-scratching audio cue dispatcher,
    /// and 3-second heartbeat elimination timer.
    /// </summary>
    [RequireComponent(typeof(PlayerNetworkState))]
    public class KillValidator : NetworkBehaviour
    {
        [Header("Audio")]
        [SerializeField] private AudioSource spatialAudioSource;
        [SerializeField] private AudioClip penScratchClip;

        private PlayerNetworkState _state;
        private readonly System.Collections.Generic.HashSet<ulong> _pendingVictims = new();

        public event Action<bool, string> OnNotebookSubmissionResult;

        private void Awake()
        {
            _state = GetComponent<PlayerNetworkState>();
            if (spatialAudioSource == null) spatialAudioSource = GetComponent<AudioSource>();
            if (penScratchClip == null) penScratchClip = CreateRuntimePenScratchClip();
        }

        private static AudioClip CreateRuntimePenScratchClip()
        {
            const int sr = 22050;
            int len = (int)(sr * 0.55f);
            float[] data = new float[len];
            float prev = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sr;
                float stroke = Mathf.Pow(Mathf.Abs(Mathf.Sin(Mathf.PI * t * 6.5f)), 1.5f);
                float white = UnityEngine.Random.value * 2f - 1f;
                float scratch = (white - prev) * 0.5f;
                prev = white;
                data[i] = Mathf.Clamp(scratch * stroke * 0.65f, -1f, 1f);
            }
            var clip = AudioClip.Create("RuntimePenScratch", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        [ServerRpc]
        public void SetNotebookOpenServerRpc(bool isOpen)
        {
            SetNotebookOpenServer(isOpen);
        }

        public void SetNotebookOpenServer(bool isOpen)
        {
            if (!IsServer || !_state.IsAlive.Value) return;
            if (_state.ServerRole != PlayerRole.NoteUser) return;

            _state.SetWritingStateServer(isOpen);

            if (isOpen)
            {
                float radius = MatchManager.Instance != null && MatchManager.Instance.Config != null
                    ? MatchManager.Instance.Config.penScratchAudioRadius
                    : 8f;
                PlayPenScratchClientRpc(transform.position, radius);
            }
        }

        [ClientRpc]
        private void PlayPenScratchClientRpc(Vector3 origin, float maxDistance)
        {
            if (spatialAudioSource == null || penScratchClip == null) return;
            spatialAudioSource.maxDistance = maxDistance;
            spatialAudioSource.PlayOneShot(penScratchClip);
        }

        [ServerRpc]
        public void SubmitNotebookNameServerRpc(string rawName)
        {
            SubmitNotebookNameServer(rawName);
        }

        public void SubmitNotebookNameServer(string rawName)
        {
            if (!IsServer || !_state.IsAlive.Value) return;
            if (_state.ServerRole != PlayerRole.NoteUser) return;
            if (MatchManager.Instance == null || MatchManager.Instance.CurrentPhase.Value != MatchPhase.Playing) return;

            string normalized = (rawName ?? string.Empty).Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(normalized))
            {
                SendResultToOwner(false, "Enter a name first.");
                return;
            }

            PlayerNetworkState matchedTarget = FindAliveHumanByAlias(normalized);
            if (matchedTarget == null)
            {
                SendResultToOwner(false, $"No match for '{normalized}'.");
                return;
            }

            if (_pendingVictims.Contains(matchedTarget.NetworkObjectId))
            {
                SendResultToOwner(false, $"'{normalized}' is already dying!");
                return;
            }

            float delay = MatchManager.Instance.Config != null
                ? MatchManager.Instance.Config.notebookHeartbeatDelay
                : 3f;

            DeathCauseType cause = DeathNoteCauses.PickRandom();
            DeathCauseInfo info = DeathNoteCauses.Get(cause);

            _pendingVictims.Add(matchedTarget.NetworkObjectId);
            matchedTarget.SendHeartbeatWarningServer(delay);
            StartCoroutine(ExecuteDelayedEliminationServer(matchedTarget, delay, cause));
            SendResultToOwner(true, $"'{normalized}' written ({info.ReasonLabel}). Heartbeat stopping...");
        }

        private PlayerNetworkState FindAliveHumanByAlias(string alias)
        {
            IReadOnlyList<PlayerNetworkState> players = MatchManager.Instance.GetRegisteredPlayers();
            foreach (PlayerNetworkState p in players)
            {
                if (p != null && p.IsAlive.Value && p.ServerRole == PlayerRole.Human && p.ServerAlias == alias)
                {
                    return p;
                }
            }
            return null;
        }

        private IEnumerator ExecuteDelayedEliminationServer(PlayerNetworkState target, float delay, DeathCauseType cause)
        {
            ulong targetId = target != null ? target.NetworkObjectId : 0;
            yield return new WaitForSeconds(delay);
            _pendingVictims.Remove(targetId);
            if (target != null && target.IsAlive.Value)
            {
                target.EliminateByDeathNoteServer(cause);
            }
        }

        private void SendResultToOwner(bool success, string message)
        {
            var targetParams = new ClientRpcParams
            {
                Send = new ClientRpcSendParams
                {
                    TargetClientIds = new[] { OwnerClientId }
                }
            };
            ReceiveSubmissionResultClientRpc(success, message, targetParams);
        }

        [ClientRpc]
        private void ReceiveSubmissionResultClientRpc(bool success, string message, ClientRpcParams rpcParams = default)
        {
            OnNotebookSubmissionResult?.Invoke(success, message);
        }
    }
}
