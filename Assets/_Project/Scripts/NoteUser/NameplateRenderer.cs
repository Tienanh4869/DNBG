using System.Collections.Generic;
using DeathNoteBR.Networking;
using DeathNoteBR.Player;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace DeathNoteBR.NoteUser
{
    /// <summary>
    /// Renders Screen-Space projected Nameplates on the local Note User client
    /// strictly from server-approved LoS updates (prevents wall clipping & mirroring).
    /// </summary>
    public class NameplateRenderer : MonoBehaviour
    {
        [SerializeField] private TMP_Text nameplatePrefab;
        [SerializeField] private Vector3 worldOffset = new(0f, 0.35f, 0f);

        private readonly Dictionary<ulong, TMP_Text> _activePlates = new();
        private readonly HashSet<ulong> _currentFrameIds = new();
        private Camera _mainCamera;
        private Canvas _overlayCanvas;

        private void Awake()
        {
            EnsureOverlayCanvas();
        }

        private void EnsureOverlayCanvas()
        {
            if (_overlayCanvas != null) return;
            _overlayCanvas = GetComponentInChildren<Canvas>(true);
            if (_overlayCanvas == null)
            {
                var canvasGo = new GameObject("NameplateOverlayCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                canvasGo.transform.SetParent(transform, false);
                _overlayCanvas = canvasGo.GetComponent<Canvas>();
                _overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                _overlayCanvas.sortingOrder = 5;
                var scaler = canvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
            }
        }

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
                    plate = CreateScreenPlate();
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

        private TMP_Text CreateScreenPlate()
        {
            EnsureOverlayCanvas();
            if (nameplatePrefab is TextMeshProUGUI)
            {
                return Instantiate(nameplatePrefab, _overlayCanvas.transform);
            }

            var go = new GameObject("NameplateLabel", typeof(RectTransform));
            go.transform.SetParent(_overlayCanvas.transform, false);
            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(220f, 44f);

            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.fontSize = 26f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(1f, 0.22f, 0.22f, 1f);
            tmp.raycastTarget = false;
            return tmp;
        }

        private void LateUpdate()
        {
            if (_mainCamera == null || !_mainCamera.isActiveAndEnabled) _mainCamera = Camera.main;
            if (_mainCamera == null || NetworkManager.Singleton == null) return;

            foreach (KeyValuePair<ulong, TMP_Text> kvp in _activePlates)
            {
                TMP_Text plate = kvp.Value;
                if (plate == null) continue;

                if (_currentFrameIds.Contains(kvp.Key) &&
                    NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(kvp.Key, out NetworkObject netObj))
                {
                    PlayerNetworkState target = netObj.GetComponent<PlayerNetworkState>();
                    Vector3 anchor = target != null ? target.NameplateAnchor.position : netObj.transform.position;
                    Vector3 screenPos = _mainCamera.WorldToScreenPoint(anchor + worldOffset);
                    if (screenPos.z > 0.1f)
                    {
                        plate.gameObject.SetActive(true);
                        plate.rectTransform.position = screenPos;
                    }
                    else
                    {
                        plate.gameObject.SetActive(false);
                    }
                }
                else
                {
                    plate.gameObject.SetActive(false);
                }
            }
        }
    }
}
