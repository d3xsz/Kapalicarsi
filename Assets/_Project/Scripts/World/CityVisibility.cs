using UnityEngine;

namespace GrandBazaar
{
    /// <summary>
    /// Çevre şehri sadece kamera çarşı çatısının üstündeyken çizilir (kuşbakışı, lobi, tanıtım).
    /// Oyuncular kapalı çarşının içinde olduğu için şehri göremez; oyun sırasında kapatmak kare süresini korur.
    /// </summary>
    public class CityVisibility : MonoBehaviour
    {
        [SerializeField] float showAboveY = 9f;

        Renderer[] renderers;
        bool visible = true;

        void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>(true);
        }

        void LateUpdate()
        {
            Camera cam = Camera.main;
            bool show = cam != null && cam.transform.position.y > showAboveY;
            if (show == visible) return;
            visible = show;
            foreach (var r in renderers)
                if (r != null) r.enabled = show;
        }
    }
}
