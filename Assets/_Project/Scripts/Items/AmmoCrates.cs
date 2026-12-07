using System.Collections.Generic;
using UnityEngine;

namespace GrandBazaar
{
    /// <summary>
    /// Mermi kutularının görüntüsü (her makinede, GameManager'ın listesine göre) ve bu makinedeki oyuncunun toplaması:
    /// kutunun yanından geçince host'a istek gider. Görünüm: sedef kakmalı sehpada kadife minder ve pirinç fişekler, üstünde dönen altın mermi (AmmoModelBuilder kurar).
    /// Parıltı yalnız mermisi eksik oyuncuda canlıdır, son iki mermide nabız gibi atar (herkes kendi ekranında görür; duvar arkasından görünmez).
    /// </summary>
    public class AmmoCrates : MonoBehaviour
    {
        GameManager gm;
        readonly List<GameObject> crates = new List<GameObject>();
        readonly List<Transform> markers = new List<Transform>();
        readonly List<Transform> halos = new List<Transform>();
        readonly List<Light> lights = new List<Light>();
        Material haloMat;
        Color haloColor;
        float lightPower, shine = 0.4f;
        float nextRequest;
        int pendingIndex = -1;

        void Awake()
        {
            gm = GetComponent<GameManager>();
            gm.AmmoChanged += Rebuild;
        }

        void OnDestroy()
        {
            if (gm != null) gm.AmmoChanged -= Rebuild;
            Clear();
            if (haloMat != null) Destroy(haloMat);
        }

        void Clear()
        {
            foreach (var c in crates) if (c != null) Destroy(c);
            crates.Clear();
            markers.Clear();
            halos.Clear();
            lights.Clear();
        }

        void Rebuild()
        {
            var pos = gm.AmmoPositions;
            var act = gm.AmmoActive;
            while (crates.Count < pos.Count) AddCrate();
            for (int i = 0; i < crates.Count; i++)
            {
                bool on = i < pos.Count && act[i];
                crates[i].SetActive(on);
                if (!on) continue;
                crates[i].transform.SetPositionAndRotation(pos[i], WallFacing(pos[i]));   // nokta zaten zeminde (AmmoSpots)
            }
            pendingIndex = -1;
        }

        /// <summary>En yakın duvara sırtını verecek şekilde döndürür (duvara paralel).</summary>
        static Quaternion WallFacing(Vector3 p)
        {
            Vector3 o = p + Vector3.up * 0.9f;   // sehpanın kendi çarpıştırıcısının üstünden
            float best = float.MaxValue; Vector3 n = Vector3.forward;
            for (int a = 0; a < 8; a++)
            {
                Vector3 d = Quaternion.Euler(0, a * 45f, 0) * Vector3.forward;
                if (Physics.Raycast(o, d, out RaycastHit h, 1.5f, ~0, QueryTriggerInteraction.Ignore) && Mathf.Abs(h.normal.y) < 0.3f && h.distance < best)
                {
                    best = h.distance;
                    n = new Vector3(h.normal.x, 0, h.normal.z).normalized;
                }
            }
            return Quaternion.LookRotation(n.sqrMagnitude > 0.01f ? n : Vector3.forward);
        }

        void AddCrate()
        {
            var root = Instantiate(Resources.Load<GameObject>("Model/MermiSehpasi"));
            root.name = "MermiSehpasi";
            crates.Add(root);
            markers.Add(root.transform.Find("Isaret"));
            var halo = root.transform.Find("Hale");
            var r = halo.GetComponent<MeshRenderer>();
            if (haloMat == null) { haloMat = new Material(r.sharedMaterial); haloColor = haloMat.GetColor("_BaseColor"); }
            r.sharedMaterial = haloMat;   // parlaklık hepsinde ortak
            halos.Add(halo);
            var l = root.GetComponentInChildren<Light>();
            lightPower = Resources.Load<GameObject>("Model/MermiSehpasi").GetComponentInChildren<Light>().intensity;
            lights.Add(l);
        }

        /// <summary>Parıltı: mermi doluysa kısık, eksikse canlı, 2 ve altında nabız gibi.</summary>
        void Shine()
        {
            var me = PlayerIdentity.Local;
            var gun = me != null ? me.GetComponent<Revolver>() : null;
            float target = gun == null || gun.Ammo >= gun.MaxAmmo ? 0.4f : 1f;
            if (gun != null && gun.Ammo <= 2) target = 1.15f + 0.35f * Mathf.Sin(Time.time * 4f);
            shine = Mathf.MoveTowards(shine, target, Time.deltaTime * 3f);
            Color c = haloColor;
            c.a *= shine;
            haloMat.SetColor("_BaseColor", c);
            var cam = Camera.main;
            for (int i = 0; i < crates.Count; i++)
            {
                if (crates[i] == null || !crates[i].activeSelf) continue;
                lights[i].intensity = lightPower * shine;
                if (cam != null) halos[i].rotation = cam.transform.rotation;
            }
        }

        void Update()
        {
            if (haloMat != null) Shine();
            float bob = Mathf.Sin(Time.time * 2.4f) * 0.06f;
            for (int i = 0; i < markers.Count; i++)
                if (markers[i] != null && crates[i].activeSelf)
                {
                    markers[i].localPosition = new Vector3(0, 1.15f + bob, 0);
                    markers[i].localRotation = Quaternion.Euler(0, Time.time * 90f, 0);
                }

            // bu makinedeki oyuncu yakındaysa topla (host doğrular)
            var me = PlayerIdentity.Local;
            if (me == null || me.IsDead || gm.Phase != GamePhase.Search || Time.time < nextRequest) return;
            var gun = me.GetComponent<Revolver>();
            if (gun == null || gun.Ammo >= gun.MaxAmmo) return;
            var pos = gm.AmmoPositions;
            var act = gm.AmmoActive;
            Vector3 p = me.transform.position;
            for (int i = 0; i < pos.Count; i++)
            {
                if (!act[i]) continue;
                Vector3 d = pos[i] - p; d.y = 0f;
                if (d.sqrMagnitude > 1.4f * 1.4f) continue;
                nextRequest = Time.time + 0.6f;
                pendingIndex = i;
                gm.RequestAmmo(i);
                return;
            }
        }
    }
}
