using Unity.Netcode;
using UnityEngine;

namespace DeathNoteBR.Player
{
    /// <summary>
    /// Controls 3rd-person blocky Death Note character visuals:
    /// hides local rig in first-person, applies character outfit/hair variant,
    /// animates walk stride, and shows the held Death Note when writing.
    /// </summary>
    [RequireComponent(typeof(PlayerNetworkState))]
    public class PlayerCharacterVisuals : NetworkBehaviour
    {
        [Header("Rig References")]
        [SerializeField] private GameObject characterRigRoot;
        [SerializeField] private GameObject heldDeathNoteProp;
        [SerializeField] private Transform leftArm;
        [SerializeField] private Transform rightArm;
        [SerializeField] private Transform leftLeg;
        [SerializeField] private Transform rightLeg;
        [SerializeField] private Renderer torsoRenderer;
        [SerializeField] private Renderer leftArmRenderer;
        [SerializeField] private Renderer rightArmRenderer;
        [SerializeField] private Renderer leftLegRenderer;
        [SerializeField] private Renderer rightLegRenderer;
        [SerializeField] private Renderer[] hairRenderers;

        [Header("Style Variants")]
        [SerializeField] private Material[] outfitMaterials;
        [SerializeField] private Material[] hairMaterials;

        public readonly NetworkVariable<int> StyleIndex = new(-1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private PlayerNetworkState _state;
        private Vector3 _lastPos;
        private float _walkCycle;

        private void Awake()
        {
            _state = GetComponent<PlayerNetworkState>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer && StyleIndex.Value < 0)
            {
                int count = outfitMaterials != null && outfitMaterials.Length > 0 ? outfitMaterials.Length : 3;
                StyleIndex.Value = Random.Range(0, count);
            }

            StyleIndex.OnValueChanged += OnStyleChanged;
            _state.IsBot.OnValueChanged += OnBotChanged;
            _state.IsWritingInNotebook.OnValueChanged += OnWritingChanged;
            _state.IsAlive.OnValueChanged += OnAliveChanged;

            ApplyStyle(StyleIndex.Value);
            UpdateRigVisibility();
            UpdateDeathNoteProp();
            _lastPos = transform.position;
        }

        public override void OnNetworkDespawn()
        {
            StyleIndex.OnValueChanged -= OnStyleChanged;
            _state.IsBot.OnValueChanged -= OnBotChanged;
            _state.IsWritingInNotebook.OnValueChanged -= OnWritingChanged;
            _state.IsAlive.OnValueChanged -= OnAliveChanged;
        }

        private void OnStyleChanged(int prev, int next) => ApplyStyle(next);
        private void OnBotChanged(bool prev, bool next) => UpdateRigVisibility();
        private void OnWritingChanged(bool prev, bool next) => UpdateDeathNoteProp();
        private void OnAliveChanged(bool prev, bool next) => UpdateRigVisibility();

        private void UpdateRigVisibility()
        {
            if (characterRigRoot == null) return;
            bool isLocalFP = IsOwner && !_state.IsBot.Value;
            characterRigRoot.SetActive(!isLocalFP && _state.IsAlive.Value);
        }

        private void UpdateDeathNoteProp()
        {
            if (heldDeathNoteProp != null)
            {
                heldDeathNoteProp.SetActive(_state.IsWritingInNotebook.Value);
            }
        }

        private void ApplyStyle(int index)
        {
            if (index < 0) return;

            if (outfitMaterials != null && outfitMaterials.Length > 0)
            {
                Material outfit = outfitMaterials[index % outfitMaterials.Length];
                if (torsoRenderer != null) torsoRenderer.sharedMaterial = outfit;
                if (leftArmRenderer != null) leftArmRenderer.sharedMaterial = outfit;
                if (rightArmRenderer != null) rightArmRenderer.sharedMaterial = outfit;
                if (leftLegRenderer != null) leftLegRenderer.sharedMaterial = outfit;
                if (rightLegRenderer != null) rightLegRenderer.sharedMaterial = outfit;
            }

            if (hairMaterials != null && hairMaterials.Length > 0 && hairRenderers != null)
            {
                Material hair = hairMaterials[index % hairMaterials.Length];
                foreach (Renderer r in hairRenderers)
                {
                    if (r != null) r.sharedMaterial = hair;
                }
            }
        }

        private void Update()
        {
            if (characterRigRoot == null || !characterRigRoot.activeSelf) return;

            Vector3 delta = transform.position - _lastPos;
            delta.y = 0f;
            float speed = delta.magnitude / Mathf.Max(Time.deltaTime, 0.001f);
            _lastPos = transform.position;

            if (speed > 0.2f)
            {
                _walkCycle += Time.deltaTime * Mathf.Clamp(speed * 2.2f, 4f, 12f);
                float swing = Mathf.Sin(_walkCycle) * 28f;
                if (leftLeg != null) leftLeg.localRotation = Quaternion.Euler(swing, 0f, 0f);
                if (rightLeg != null) rightLeg.localRotation = Quaternion.Euler(-swing, 0f, 0f);
                if (leftArm != null) leftArm.localRotation = Quaternion.Euler(-swing * 0.7f, 0f, 0f);
                if (rightArm != null) rightArm.localRotation = Quaternion.Euler(swing * 0.7f, 0f, 0f);
            }
            else
            {
                if (leftLeg != null) leftLeg.localRotation = Quaternion.Lerp(leftLeg.localRotation, Quaternion.identity, Time.deltaTime * 10f);
                if (rightLeg != null) rightLeg.localRotation = Quaternion.Lerp(rightLeg.localRotation, Quaternion.identity, Time.deltaTime * 10f);
                if (leftArm != null) leftArm.localRotation = Quaternion.Lerp(leftArm.localRotation, Quaternion.identity, Time.deltaTime * 10f);
                if (rightArm != null) rightArm.localRotation = Quaternion.Lerp(rightArm.localRotation, Quaternion.identity, Time.deltaTime * 10f);
            }
        }
    }
}
