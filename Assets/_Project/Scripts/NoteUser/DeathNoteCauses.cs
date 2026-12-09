using System.Collections;
using UnityEngine;

namespace DeathNoteBR.NoteUser
{
    public enum DeathCauseType : byte
    {
        HeartAttack = 0,
        FallingBrick = 1,
        LightningStrike = 2,
        FallingCrate = 3,
        PoisonCollapse = 4,
        SlipAndFall = 5
    }

    public readonly struct DeathCauseInfo
    {
        public readonly DeathCauseType Type;
        public readonly string ReasonLabel;
        public readonly string Headline;
        public readonly string Detail;
        public readonly Color Accent;

        public DeathCauseInfo(DeathCauseType type, string reasonLabel, string headline, string detail, Color accent)
        {
            Type = type;
            ReasonLabel = reasonLabel;
            Headline = headline;
            Detail = detail;
            Accent = accent;
        }
    }

    /// <summary>
    /// Registry of Death Note elimination causes and their 3D world VFX.
    /// </summary>
    public static class DeathNoteCauses
    {
        private static readonly DeathCauseInfo[] AllCauses =
        {
            new(DeathCauseType.HeartAttack, "Heart Attack", "SUDDEN HEART ATTACK", "Your heart stopped beating 3 seconds after Kira wrote your name.", new Color(0.85f, 0.14f, 0.18f)),
            new(DeathCauseType.FallingBrick, "Falling Brick", "CRUSHED BY A FALLING BRICK", "A heavy brick fell out of nowhere and struck you from above!", new Color(0.82f, 0.32f, 0.18f)),
            new(DeathCauseType.LightningStrike, "Lightning Strike", "STRUCK BY LIGHTNING", "A sudden bolt of lightning hit you from a clear sky!", new Color(0.25f, 0.85f, 1f)),
            new(DeathCauseType.FallingCrate, "Falling Crate", "CRUSHED BY CARGO CRATE", "A wooden cargo crate dropped right on top of you!", new Color(0.76f, 0.52f, 0.22f)),
            new(DeathCauseType.PoisonCollapse, "Sudden Poison", "MYSTERIOUS POISON", "You collapsed from an untraceable toxin written in the Death Note.", new Color(0.68f, 0.25f, 0.90f)),
            new(DeathCauseType.SlipAndFall, "Slip & Fall", "FATAL ACCIDENT", "You slipped suddenly and suffered a fatal fall!", new Color(0.75f, 0.75f, 0.82f)),
        };

        public static DeathCauseType PickRandom()
        {
            return (DeathCauseType)Random.Range(0, AllCauses.Length);
        }

        public static DeathCauseInfo Get(DeathCauseType type)
        {
            int idx = (int)type;
            if (idx < 0 || idx >= AllCauses.Length) idx = 0;
            return AllCauses[idx];
        }

        public static void SpawnWorldVfx(MonoBehaviour runner, Vector3 targetPos, DeathCauseType cause)
        {
            if (runner == null) return;
            runner.StartCoroutine(PlayWorldVfxRoutine(targetPos, cause));
        }

        private static Material CreateUnlitMat(Color c)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(unlit);
            mat.SetColor("_BaseColor", c);
            mat.color = c;
            return mat;
        }

        private static IEnumerator PlayWorldVfxRoutine(Vector3 targetPos, DeathCauseType cause)
        {
            switch (cause)
            {
                case DeathCauseType.FallingBrick:
                case DeathCauseType.FallingCrate:
                {
                    bool isBrick = cause == DeathCauseType.FallingBrick;
                    var prop = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    prop.name = isBrick ? "DeathNote_FallingBrick" : "DeathNote_FallingCrate";
                    Object.Destroy(prop.GetComponent<Collider>());
                    prop.transform.localScale = isBrick ? new Vector3(0.7f, 0.35f, 0.4f) : new Vector3(1.2f, 1.2f, 1.2f);
                    prop.GetComponent<Renderer>().sharedMaterial = CreateUnlitMat(
                        isBrick ? new Color(0.72f, 0.22f, 0.16f) : new Color(0.66f, 0.45f, 0.22f));

                    Vector3 start = targetPos + Vector3.up * 6.5f;
                    Vector3 end = targetPos + Vector3.up * 0.2f;
                    float t = 0f;
                    const float dropDur = 0.28f;
                    while (t < dropDur)
                    {
                        t += Time.deltaTime;
                        float p = Mathf.Clamp01(t / dropDur);
                        prop.transform.position = Vector3.Lerp(start, end, p * p);
                        prop.transform.Rotate(0f, 180f * Time.deltaTime, 90f * Time.deltaTime);
                        yield return null;
                    }
                    yield return new WaitForSeconds(2.5f);
                    if (prop != null) Object.Destroy(prop);
                    break;
                }

                case DeathCauseType.LightningStrike:
                {
                    var bolt = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    bolt.name = "DeathNote_Lightning";
                    Object.Destroy(bolt.GetComponent<Collider>());
                    bolt.transform.position = targetPos + Vector3.up * 9f;
                    bolt.transform.localScale = new Vector3(0.35f, 9f, 0.35f);
                    bolt.GetComponent<Renderer>().sharedMaterial = CreateUnlitMat(new Color(0.45f, 0.92f, 1f));
                    yield return new WaitForSeconds(0.35f);
                    if (bolt != null) Object.Destroy(bolt);
                    break;
                }

                case DeathCauseType.PoisonCollapse:
                default:
                {
                    Color col = Get(cause).Accent;
                    Material mat = CreateUnlitMat(col);
                    var puffs = new GameObject[5];
                    for (int i = 0; i < puffs.Length; i++)
                    {
                        var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        s.name = "DeathNote_VfxPuff";
                        Object.Destroy(s.GetComponent<Collider>());
                        s.transform.position = targetPos + Random.insideUnitSphere * 0.4f;
                        s.transform.localScale = Vector3.one * 0.35f;
                        s.GetComponent<Renderer>().sharedMaterial = mat;
                        puffs[i] = s;
                    }
                    float t = 0f;
                    while (t < 1.0f)
                    {
                        t += Time.deltaTime;
                        foreach (var s in puffs)
                        {
                            if (s != null) s.transform.position += Vector3.up * (1.2f * Time.deltaTime);
                        }
                        yield return null;
                    }
                    foreach (var s in puffs)
                    {
                        if (s != null) Object.Destroy(s);
                    }
                    break;
                }
            }
        }
    }
}
