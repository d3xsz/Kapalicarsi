using Unity.Netcode;
using UnityEngine;

namespace GrandBazaar
{
    /// <summary>
    /// GameManager ekleri: para arabası güvenliklerinin savunması (host yetkili).
    /// Güvenlik, görüş alanında ve arada duvar yokken silahını çekmiş bir oyuncu görürse durur, silahını çeker ve kısa bir
    /// tepki süresinden sonra ateş eder. Arkadan yaklaşan görülmez, ama ilk kurşunda iki güvenlik de ateş edene döner.
    /// Bir kez silahla gördükleri oyuncuyu tanırlar: silahını indirse de gördükleri yerde ateş ederler. Oyuncu gözden
    /// kaybolursa araba yoluna devam eder. Oyuncu ölünce ya da kılık
    /// değiştirince, bir de arabanın güvenlikleri değişince unuturlar.
    /// </summary>
    public partial class GameManager
    {
        // Öneri değerler, playtest'te ayarlanır.
        public const int GuardMaxHp = 2;
        const float GuardSight = 20f;            // görüş uzaklığı (m)
        const float GuardHalfAngle = 65f;        // baktığı yönün iki yanı (derece)
        const float GuardReaction = 1.0f;        // fark edince ilk ateşe kadar (sn)
        const float GuardFireMin = 1.2f, GuardFireMax = 1.6f;
        const float GuardHitNear = 0.65f, GuardHitFar = 0.3f;   // isabet ihtimali: 4 m'de ve görüş sınırında
        const float GuardMovingFactor = 0.6f;    // hedef koşuyorsa isabet çarpanı
        const float GuardThreatMemory = 1.0f;    // gözden kaybolduktan sonra ateşi sürdürme (sn)
        const float GuardForget = 4f;            // sonra vazgeçme (sn)

        // canlar: 2'şer bit (güvenlik 0: bit 0-1, güvenlik 1: bit 2-3)
        readonly NetworkVariable<byte> guardHp = new NetworkVariable<byte>(0);
        // nişan alınan oyuncu (0: yok)
        readonly NetworkVariable<ulong> guardTarget0 = new NetworkVariable<ulong>(0);
        readonly NetworkVariable<ulong> guardTarget1 = new NetworkVariable<ulong>(0);
        // güvenlikler çatışmadayken araba bekler
        readonly NetworkVariable<bool> cartHalted = new NetworkVariable<bool>(false);

        readonly float[] guardFireAt = new float[2];
        readonly float[] guardThreatAt = new float[2];      // hedefi en son açıkta gördüğü an
        readonly Vector3[] guardTargetPos = new Vector3[2]; // hedefin hızını ölçmek için
        readonly float[] guardTargetSpeed = new float[2];
        readonly System.Collections.Generic.HashSet<ulong> guardKnown = new System.Collections.Generic.HashSet<ulong>();   // silahla gördükleri oyuncular (ikisi paylaşır)
        float nextGuardTick, lastGuardTick;
        static readonly RaycastHit[] sightHits = new RaycastHit[24];

        public int CartGuardHp(int i) => (guardHp.Value >> (i * 2)) & 3;
        public bool CartGuardAlive(int i) => CartGuardHp(i) > 0;
        /// <summary>Güvenliğin nişan aldığı oyuncu (yoksa null).</summary>
        public PlayerIdentity CartGuardTarget(int i) => FindPlayer((i == 0 ? guardTarget0 : guardTarget1).Value);

        static PlayerIdentity FindPlayer(ulong id)
        {
            if (id == 0) return null;
            foreach (PlayerIdentity p in PlayerIdentity.All)
                if (p != null && p.IsSpawned && p.NetworkObjectId == id) return p;
            return null;
        }

        void SetGuardHp(int i, int hp) => guardHp.Value = (byte)((guardHp.Value & ~(3 << (i * 2))) | (hp << (i * 2)));

        void SetGuardTarget(int i, PlayerIdentity p)
        {
            var v = i == 0 ? guardTarget0 : guardTarget1;
            ulong id = p != null ? p.NetworkObjectId : 0;
            if (v.Value != id) v.Value = id;
        }

        void ServerResetGuards(int hp)
        {
            guardKnown.Clear();
            for (int i = 0; i < 2; i++) { SetGuardHp(i, hp); SetGuardTarget(i, null); }
            cartHalted.Value = false;
        }

        /// <summary>Host: oyuncu öldü ya da kılık değiştirdi; güvenlikler onu artık tanımaz.</summary>
        public void ServerGuardsForget(PlayerIdentity p)
        {
            if (!IsServer || p == null) return;
            guardKnown.Remove(p.NetworkObjectId);
            for (int i = 0; i < 2; i++) if (CartGuardTarget(i) == p) SetGuardTarget(i, null);
        }

        void SetCartHalted(bool on)
        {
            if (cartHalted.Value == on) return;
            cartDistance.Value = CartDistanceNow;   // iki durumda da bulunduğu yerden
            cartSince.Value = NetworkManager.ServerTime.Time;
            cartHalted.Value = on;
        }

        // ------------------------------------------------------------------ Host: görme ve ateş

        void ServerTickGuards(MoneyCart cart)
        {
            if (Time.time < nextGuardTick) return;
            float dt = Mathf.Max(0.01f, Time.time - lastGuardTick);
            lastGuardTick = Time.time;
            nextGuardTick = Time.time + 0.1f;

            for (int i = 0; i < 2; i++)
            {
                if (!CartGuardAlive(i)) { SetGuardTarget(i, null); continue; }
                cart.GuardPose(i, CartDistanceNow, out Vector3 pos, out Quaternion facing);
                Vector3 eye = pos + Vector3.up * 1.55f;
                PlayerIdentity target = CartGuardTarget(i);
                if (target != null && target.IsDead) { SetGuardTarget(i, null); target = null; }

                if (target == null)
                {
                    target = FindThreat(eye, facing * Vector3.forward);
                    if (target == null) continue;
                    AlertGuard(i, target, GuardReaction);
                }

                guardTargetSpeed[i] = Vector3.Distance(target.transform.position, guardTargetPos[i]) / dt;
                guardTargetPos[i] = target.transform.position;
                bool visible = CanSee(eye, target);
                if (visible) guardThreatAt[i] = Time.time;
                float calm = Time.time - guardThreatAt[i];
                if (calm > GuardForget) { SetGuardTarget(i, null); continue; }
                if (!visible || calm > GuardThreatMemory || Time.time < guardFireAt[i]) continue;
                guardFireAt[i] = Time.time + Random.Range(GuardFireMin, GuardFireMax);
                ServerGuardFire(i, eye, target);
            }
            SetCartHalted(guardTarget0.Value != 0 || guardTarget1.Value != 0);
        }

        static bool IsArmed(PlayerIdentity p)
        {
            Revolver gun = p.GetComponent<Revolver>();
            return gun != null && (gun.IsAiming || gun.KnifeOut);
        }

        /// <summary>Görüş alanındaki en yakın silahlı ya da daha önce tanınmış oyuncu.</summary>
        PlayerIdentity FindThreat(Vector3 eye, Vector3 forward)
        {
            PlayerIdentity best = null;
            float bestDist = GuardSight;
            foreach (PlayerIdentity p in PlayerIdentity.All)
            {
                if (p == null || !p.IsSpawned || p.IsDead || (!IsArmed(p) && !guardKnown.Contains(p.NetworkObjectId))) continue;
                Vector3 to = p.transform.position - eye;
                to.y = 0f;
                if (to.magnitude >= bestDist || Vector3.Angle(forward, to) > GuardHalfAngle || !CanSee(eye, p)) continue;
                best = p;
                bestDist = to.magnitude;
            }
            return best;
        }

        /// <summary>Arada duvar, kapı, tezgâh yok mu? (baş ya da göğüs görünüyorsa yeter; insanlar ve araba kapatmaz)</summary>
        static bool CanSee(Vector3 eye, PlayerIdentity p)
        {
            Vector3 feet = p.transform.position;
            if ((feet - eye).sqrMagnitude > (GuardSight + 6f) * (GuardSight + 6f)) return false;
            return Clear(eye, feet + Vector3.up * 1.5f) || Clear(eye, feet + Vector3.up * 1.0f);
        }

        static bool Clear(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            int n = Physics.RaycastNonAlloc(from, d.normalized, sightHits, d.magnitude, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (!IsPerson(sightHits[i].collider)) return false;
            return true;
        }

        static bool IsPerson(Collider c) =>
            c.GetComponentInParent<MoneyCart>() != null || c.GetComponentInParent<PlayerIdentity>() != null || c.GetComponentInParent<NpcAgent>() != null;

        void AlertGuard(int i, PlayerIdentity target, float reaction)
        {
            bool first = guardTarget0.Value != target.NetworkObjectId && guardTarget1.Value != target.NetworkObjectId;
            SetGuardTarget(i, target);
            guardThreatAt[i] = Time.time;
            guardFireAt[i] = Time.time + reaction + i * 0.35f;   // ikisi aynı anda ateş etmesin
            guardTargetPos[i] = target.transform.position;
            bool isNew = guardKnown.Add(target.NetworkObjectId);
            if (!first) return;
            target.NotifyOwner(isNew ? "Güvenlik seni silahla gördü! Artık tanıyorlar, gözden kaybol." : "Güvenlik seni tanıdı! Gözden kaybol.");
            Telemetry.Event("guard_alert", target, target.transform.position, $"guard={i}");
        }

        /// <summary>Host: güvenliklere ateş edildi; hayatta olan ikisi de ateş edene döner (arkadan olsa da).</summary>
        void ServerProvokeGuards(PlayerIdentity shooter)
        {
            if (shooter == null || shooter.IsDead) return;
            for (int i = 0; i < 2; i++)
            {
                if (!CartGuardAlive(i)) continue;
                if (CartGuardTarget(i) == null) AlertGuard(i, shooter, GuardReaction * 0.7f);
            }
            SetCartHalted(guardTarget0.Value != 0 || guardTarget1.Value != 0);
        }

        void ServerGuardFire(int i, Vector3 eye, PlayerIdentity target)
        {
            Vector3 chest = target.transform.position + Vector3.up * 1.15f;
            Vector3 dir = (chest - eye).normalized;
            float dist = Vector3.Distance(eye, chest);
            float chance = Mathf.Lerp(GuardHitNear, GuardHitFar, Mathf.InverseLerp(4f, GuardSight, dist));
            if (guardTargetSpeed[i] > 2.2f) chance *= GuardMovingFactor;
            bool hit = Random.value < chance;
            Vector3 end = chest;
            bool impact = false;
            if (!hit)
            {
                // yanından geçer: hedefin omzunun dışına, ilk duvara kadar
                Vector3 side = Vector3.Cross(Vector3.up, dir) * (Random.value < 0.5f ? -1f : 1f);
                Vector3 missDir = (chest + side * Random.Range(0.45f, 0.9f) + Vector3.up * Random.Range(-0.2f, 0.4f) - eye).normalized;
                end = eye + missDir * 35f;
                float best = 35f;
                int n = Physics.RaycastNonAlloc(eye, missDir, sightHits, 35f, ~0, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < n; k++)
                {
                    if (sightHits[k].distance >= best || IsPerson(sightHits[k].collider)) continue;
                    best = sightHits[k].distance;
                    end = sightHits[k].point;
                    impact = true;
                }
            }
            GuardShotRpc((byte)i, end, impact);
            if (NpcSpawner.Instance != null)
                foreach (NpcAgent npc in NpcSpawner.Instance.Npcs)
                    if (npc != null && (npc.transform.position - eye).sqrMagnitude < 81f) npc.Panic(eye);
            Telemetry.Event("guard_shot", target, target.transform.position, $"guard={i};hit={(hit ? 1 : 0)}");
            if (!hit) return;

            if (target.HasVest)
            {
                target.ServerSetVest(false);
                target.NotifyOwner("Güvenlik seni vurdu, çelik yeleğin kurşunu durdurdu! Yelek gitti.");
                return;
            }
            target.ServerAddDeath();
            target.ServerKill("Güvenlik seni vurdu", eye);
            ServerTeamEvent(target.Team, EventBad, $"{target.DisplayName} güvenliğe vuruldu!", $"{PlayerIdentity.RespawnDelay:0} sn sonra yeniden doğacak.", target.OwnerClientId);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void GuardShotRpc(byte guard, Vector3 end, bool impact)
        {
            if (MoneyCart.Instance != null) MoneyCart.Instance.PlayGuardShot(guard, end, impact);
        }
    }
}
