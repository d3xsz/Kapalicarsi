using UnityEngine;

namespace GrandBazaar
{
    /// <summary>
    /// Atış efekti: namlu alevi (kısa sıcak ışık + parlak yıldız), mermi izi (incelen çizgi) ve çarptığı yerde toz/kıvılcım.
    /// Kendi kendini söndürür ve yok eder. Ağdan bağımsız, her makinede yerel.
    /// </summary>
    public class ShotFx : MonoBehaviour
    {
        static Material lineMat, flashMat, dustMat;
        LineRenderer tracer;
        Light flash, spark;
        Transform star;
        Transform[] dust;
        Vector3[] dustVel;
        float t0;
        const float Life = 0.55f;

        public static void Spawn(Vector3 muzzle, Vector3 end, bool impact)
        {
            var go = new GameObject("AtisEfekti");
            go.transform.position = muzzle;
            go.AddComponent<ShotFx>().Build(muzzle, end, impact);
        }

        // Hazır malzemeler (Resources/Malzeme): oyun içinde Shader.Find ile üretilen malzeme build'de pembe görünüyordu.
        static Material Mat(string name) => Resources.Load<Material>("Malzeme/" + name);

        void Build(Vector3 muzzle, Vector3 end, bool impact)
        {
            t0 = Time.time;
            lineMat ??= Mat("M_AtisIzi");
            flashMat ??= Mat("M_AtisAlev");
            dustMat ??= Mat("M_AtisToz");

            tracer = gameObject.AddComponent<LineRenderer>();
            tracer.sharedMaterial = lineMat;
            tracer.positionCount = 2;
            tracer.SetPosition(0, muzzle);
            tracer.SetPosition(1, end);
            tracer.startWidth = 0.02f;
            tracer.endWidth = 0.008f;
            tracer.startColor = new Color(1f, 0.92f, 0.65f, 0.95f);
            tracer.endColor = new Color(1f, 0.85f, 0.5f, 0.35f);
            tracer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tracer.receiveShadows = false;

            var fl = new GameObject("Alev");
            fl.transform.SetParent(transform, false);
            flash = fl.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.color = new Color(1f, 0.72f, 0.35f);
            flash.range = 7f;
            flash.intensity = 9f;
            flash.shadows = LightShadows.None;

            // namlu yıldızı: kameraya dönük iki çapraz ince dörtgen yerine küçük parlak küre (low-poly stile uygun)
            var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(s.GetComponent<Collider>());
            s.name = "Yildiz";
            s.transform.SetParent(transform, false);
            s.transform.localScale = Vector3.one * 0.16f;
            s.GetComponent<MeshRenderer>().sharedMaterial = flashMat;
            s.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            star = s.transform;

            if (impact)
            {
                var sp = new GameObject("Kivilcim");
                sp.transform.position = end;
                sp.transform.SetParent(transform, true);
                spark = sp.AddComponent<Light>();
                spark.type = LightType.Point;
                spark.color = new Color(1f, 0.8f, 0.5f);
                spark.range = 2.5f;
                spark.intensity = 4f;
                spark.shadows = LightShadows.None;
                Vector3 back = (muzzle - end).normalized;
                dust = new Transform[6];
                dustVel = new Vector3[6];
                for (int i = 0; i < dust.Length; i++)
                {
                    var d = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(d.GetComponent<Collider>());
                    d.transform.SetParent(transform, false);
                    d.transform.position = end + back * 0.03f;
                    d.transform.localScale = Vector3.one * Random.Range(0.03f, 0.06f);
                    d.transform.rotation = Random.rotation;
                    var r = d.GetComponent<MeshRenderer>();
                    r.sharedMaterial = dustMat;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    dust[i] = d.transform;
                    dustVel[i] = (back + Random.insideUnitSphere * 0.8f).normalized * Random.Range(1.2f, 2.6f) + Vector3.up * 0.6f;
                }
            }
        }

        void Update()
        {
            float t = Time.time - t0;
            float k = Mathf.Clamp01(t / 0.07f);          // alev çok kısa
            float kt = Mathf.Clamp01(t / 0.07f);         // iz biraz daha uzun
            if (flash != null) flash.intensity = Mathf.Lerp(9f, 0f, k);
            if (spark != null) spark.intensity = Mathf.Lerp(4f, 0f, Mathf.Clamp01(t / 0.1f));
            if (star != null) star.localScale = Vector3.one * Mathf.Lerp(0.18f, 0.02f, k);
            if (tracer != null)
            {
                // opak malzeme: saydamlaşmak yerine incelerek söner (kısa)
                tracer.startWidth = Mathf.Lerp(0.02f, 0f, kt);
                tracer.endWidth = Mathf.Lerp(0.008f, 0f, kt);
                if (kt >= 1f) tracer.enabled = false;
            }
            if (dust != null)
                for (int i = 0; i < dust.Length; i++)
                {
                    dustVel[i] += Vector3.down * 6f * Time.deltaTime;
                    dust[i].position += dustVel[i] * Time.deltaTime;
                    dust[i].localScale *= 1f - 2.5f * Time.deltaTime;
                }
            if (t > Life) Destroy(gameObject);
        }
    }
}
