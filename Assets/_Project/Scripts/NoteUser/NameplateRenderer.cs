using System.Collections.Generic;
using DeathNoteBR.Networking;
using DeathNoteBR.Player;
using TMPro;
using Unity.Netcode;
using UnityEngine;

namespace DeathNoteBR.NoteUser
{
    /// <summary>
    /// Renders floating world-space Nameplates on the local Note User client
    /// strictly from server-approved LoS updates.
    /// </summary>
    public class NameplateRenderer : MonoBehaviour
    {
        [SerializeField] private TMP_Text nameplatePrefab;
        [SerializeField] private Vector3 worldOffset = new(0f, 0.45f, 0f);

        private readonly Dictionary<ulong, TMP_Text> _activePlates = new();
        private readonly HashSet<ulong> _currentFrameIds = new();
        private Camera _mainCamera;

        private void OnEnable()
        {
            if (NameplateVisibilitySystem.Instance != null)
            {
                NameplateVisibilitySystem.Instance.OnVisibleNameplatesUpdated += HandleNameplatesUpdated;
            }
        }

        private void Start()
        {
            if (NameplateVisibilitySystem.Instance != null)
            {
                NameplateVisibilitySystem.Instance.OnVisibleNameplatesUpdated -= HandleNameplatesUpdated;
                NameplateVisibilitySystem.Instance.OnVisibleNameplatesUpdated += HandleNameplatesUpdated;
            }
        }

        private void OnDisable()
        {
            if (NameplateVisibilitySystem.Instance != null)
            {
                NameplateVisibilitySystem.Instance.OnVisibleNameplatesUpdated -= HandleNameplatesUpdated;
            }
        }

        private void HandleNameplatesUpdated(VisibleNameplateData[] visibleTargets)
        {
            _currentFrameIds.Clear();

            foreach (VisibleNameplateData data in visibleTargets)
            {
                _currentFrameIds.Add(data.TargetNetworkObjectId);

                if (!_activePlates.TryGetValue(data.TargetNetworkObjectId, out TMP_Text plate))
                {
                    if (nameplatePrefab == null) continue;
                    plate = Instantiate(nameplatePrefab, transform);
                    _activePlates[data.TargetNetworkObjectId] = plate;
                }

                plate.gameObject.SetActive(true);
                plate.text = data.Alias.ToString();
            }

            // Hide any previously visible plates that are no longer in LoS
            foreach (KeyValuePair<ulong, TMP_Text> kvp in _activePlates)
            {
                if (!_currentFrameIds.Contains(kvp.Key) && kvp.Value != null)
                {
                    kvp.Value.gameObject.SetActive(false);
                }
            }
        }

        private void LateUpdate()
        {
            if (_mainCamera == null) _mainCamera = Camera.main;
            if (_mainCamera == null || NetworkManager.Singleton == null) return;

            foreach (KeyValuePair<ulong, TMP_Text> kvp in _activePlates)
            {
                TMP_Text plate = kvp.Value;
                if (plate == null || !plate.gameObject.activeSelf) continue;

                if (NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(kvp.Key, out NetworkObject netObj))
                {
                    PlayerNetworkState target = netObj.GetComponent<PlayerNetworkState>();
                    Vector3 anchor = target != null ? target.NameplateAnchor.position : netObj.transform.position;
                    plate.transform.position = anchor + worldOffset;
                    plate.transform.rotation = _mainCamera.transform.rotation;
                }
                else
                {
                    plate.gameObject.SetActive(false);
                }
            }
        }
    }
}
