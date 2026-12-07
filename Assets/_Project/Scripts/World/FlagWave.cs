using UnityEngine;

namespace GrandBazaar
{
    /// <summary>
    /// Bayrakların hafif dalgalanması: birleştirilmiş bayrak mesh'inin kopyasında, üst kenar (uv.y = 1, iplere bağlı)
    /// sabit kalır, aşağı doğru artan küçük bir dalga bezin normal yönünde gezer. Her bayrak konumuna göre farklı fazda.
    /// Sadece görüntü; çarpıştırıcı yok, ağ verisi yok. WorldBuilder.Decor bayrak nesnesine ekler.
    /// </summary>
    [RequireComponent(typeof(MeshFilter))]
    public class FlagWave : MonoBehaviour
    {
        [SerializeField] float amplitude = 0.05f;   // m (alt kenarda)
        [SerializeField] float speed = 1.6f;
        [SerializeField] float waveLength = 1.3f;   // bez boyunca dalga sıklığı

        Mesh mesh;
        Vector3[] baseVerts, verts, baseNormals;
        float[] weight, phase, along;

        void Start()
        {
            var mf = GetComponent<MeshFilter>();
            if (mf.sharedMesh == null || !mf.sharedMesh.isReadable) { enabled = false; return; }
            mesh = Instantiate(mf.sharedMesh);
            mesh.MarkDynamic();
            mf.sharedMesh = mesh;
            baseVerts = mesh.vertices;
            baseNormals = mesh.normals;
            verts = (Vector3[])baseVerts.Clone();
            var uv = mesh.uv;
            weight = new float[baseVerts.Length];
            phase = new float[baseVerts.Length];
            along = new float[baseVerts.Length];
            for (int i = 0; i < baseVerts.Length; i++)
            {
                float down = 1f - Mathf.Clamp01(uv[i].y);              // üst kenar 0, alt kenar 1
                weight[i] = down * down * 0.6f + down * 0.4f;
                along[i] = uv[i].x;
                Vector3 w = transform.TransformPoint(baseVerts[i]);
                phase[i] = (Mathf.Round(w.x * 0.5f) * 1.7f + Mathf.Round(w.z * 0.5f) * 2.3f) % 6.283f;   // bayrak başına sabit faz
            }
        }

        void Update()
        {
            if (mesh == null) return;
            float t = Time.time * speed;
            for (int i = 0; i < verts.Length; i++)
            {
                float s = Mathf.Sin(t + phase[i] + along[i] * 6.283f / waveLength) * 0.7f
                        + Mathf.Sin(t * 0.63f + phase[i] * 1.3f) * 0.3f;
                verts[i] = baseVerts[i] + baseNormals[i] * (s * amplitude * weight[i]);
            }
            mesh.vertices = verts;
            mesh.RecalculateNormals();
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }
    }
}
