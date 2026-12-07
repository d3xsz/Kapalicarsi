using System.Collections;
using UnityEngine;

namespace GrandBazaar
{
    /// <summary>
    /// Kepengi yukarıdan aşağı indirir / yukarı toplar (üst kenar sabit, boy büyür).
    /// Küp tabanlı parçalar için: nesnenin yerel y ekseni ebeveynin yukarısıyla aynı olmalı.
    /// Kalkınca nesne kapanır (NavMesh ve çarpışma yok); inerken açılır ve kademeli uzar.
    /// </summary>
    public class RollShutter : MonoBehaviour
    {
        [SerializeField] float duration = 2.4f;

        Vector3 fullScale, fullPos;
        bool init;
        float k;           // 0 = toplu (yukarıda), 1 = tamamen inik (inik değilken nesne kapalı ve tam boy)
        Coroutine routine;

        void Init()
        {
            if (init) return;
            fullScale = transform.localScale;
            fullPos = transform.localPosition;
            init = true;
        }

        public void Set(bool down, bool instant)
        {
            Init();
            if (routine != null) { StopCoroutine(routine); routine = null; }
            if (instant || !isActiveAndEnabled && !down)
            {
                if (down) Apply(1f); else StoreUp();
                gameObject.SetActive(down);
                return;
            }
            gameObject.SetActive(true);
            if (!isActiveAndEnabled) { Apply(down ? 1f : 0f); return; }   // ebeveyn kapalıysa animasyon yok
            routine = StartCoroutine(Animate(down ? 1f : 0f));
        }

        IEnumerator Animate(float target)
        {
            float start = k;
            float time = Mathf.Abs(target - start) * duration;
            for (float t = 0; t < time; t += Time.deltaTime)
            {
                float x = t / time;
                Apply(Mathf.Lerp(start, target, x * x * (3f - 2f * x)));
                yield return null;
            }
            Apply(target);
            routine = null;
            if (target <= 0f) { StoreUp(); gameObject.SetActive(false); }
        }

        /// <summary>Kalkık durum: nesne kapalı ama tam boyunda saklanır (sahneye küçük boy kaydedilmesin).</summary>
        void StoreUp()
        {
            k = 0f;
            transform.localScale = fullScale;
            transform.localPosition = fullPos;
        }

        void Apply(float value)
        {
            k = value;
            float top = fullPos.y + fullScale.y * 0.5f;
            float h = Mathf.Max(0.02f, fullScale.y * value);
            transform.localScale = new Vector3(fullScale.x, h, fullScale.z);
            transform.localPosition = new Vector3(fullPos.x, top - h * 0.5f, fullPos.z);
        }

        /// <summary>Alt nesnelerdeki tüm kepenkleri indirir/kaldırır.</summary>
        public static void SetAll(Transform root, bool down, bool instant)
        {
            foreach (var r in root.GetComponentsInChildren<RollShutter>(true)) r.Set(down, instant);
        }
    }
}
