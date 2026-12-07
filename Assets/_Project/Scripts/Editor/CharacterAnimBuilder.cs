using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Floreswa karakterleri (Blender metarig, Generic) için bekleme / yürüme / koşma animasyonlarını kodla üretir
    /// ve hızla karışan Animator'ı (blend tree, "Speed") kurar. Tüm modeller aynı iskeleti kullandığı için
    /// klipler hepsine uyar. Kemik dönüşleri karakter eksenlerinde (X sağ, Y yukarı, Z ileri) tanımlanır ve
    /// dinlenme pozuna göre yerel dönüşe çevrilir (kemiklerin kendi eksen yönelimi önemli değil).
    /// Menü: GrandBazaar → Karakter → Animasyonları ve Seti Üret
    /// </summary>
    public static class CharacterAnimBuilder
    {
        const string ModelDir = "Assets/_Project/Floreswa/Models/";
        const string OutDir = "Assets/_Project/Art/Characters/";
        const float Fps = 30f;

        class Rig
        {
            public GameObject root;
            public Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
            public Dictionary<string, Quaternion> restLocal = new Dictionary<string, Quaternion>();
            public Dictionary<string, Quaternion> restWorld = new Dictionary<string, Quaternion>();
            public Dictionary<string, Vector3> restPos = new Dictionary<string, Vector3>();
            public Dictionary<string, string> path = new Dictionary<string, string>();
        }

        /// <summary>Bir karedeki poz: kemik adı → karakter ekseninde ek dönüş; kalça yükseklik farkı.</summary>
        class Pose
        {
            public Dictionary<string, Quaternion> rot = new Dictionary<string, Quaternion>();
            public float hipsUp;
            public float hipsSide;
        }

        static Quaternion Rx(float a) => Quaternion.AngleAxis(a, Vector3.right);
        static Quaternion Ry(float a) => Quaternion.AngleAxis(a, Vector3.up);
        static Quaternion Rz(float a) => Quaternion.AngleAxis(a, Vector3.forward);
        static float Pos(float x) => Mathf.Max(0f, x);

        // Not: Rx(+a) aşağı bakan bir kemiği GERİ, öne bakan bir kemiği AŞAĞI çevirir (Unity sol el kuralı).
        // Kollar A-pozda (~45°). Yürürken gövdeye yaklaşır (ArmDownWalk), koşarken dirsekler gövdeye
        // yapışmasın diye daha az indirilir (ArmDownRun) ve kol biraz dışa açılır.
        const float ArmDownWalk = 31f;
        const float ArmDownRun = 28f;
        const float ArmDownIdle = 30f;
        // Modelin dinlenme pozunda ayaklar kalçadan dışa açık (ayak ±19 cm, kalça ±10 cm): bacaklar içe toplanır,
        // ayak bileği aynı açıyla geri döndürülür ki taban düz kalsın.
        const float LegIn = 6f;

        static Pose Walk(float p)
        {
            float f = p * Mathf.PI * 2f, s = Mathf.Sin(f), c = Mathf.Cos(f);
            var o = new Pose();
            // kalça: öne +, f=π/2'de sol topuk yere basar
            o.rot["thigh.L"] = Rx(-24f * s + 4f) * Rz(LegIn);
            o.rot["thigh.R"] = Rx(24f * s + 4f) * Rz(-LegIn);
            // diz: salınımda (bacak öne giderken) çok, basma anında hafif esneme
            // diz: ayak yerden kalkarken (uyluk geride) en çok bükülür, öne gelirken açılır
            o.rot["shin.L"] = Rx(5f + 42f * Mathf.Pow(Pos(Mathf.Cos(f + 0.75f)), 1.6f) + 8f * Pos(Mathf.Sin(f - 1.9f)));
            o.rot["shin.R"] = Rx(5f + 42f * Mathf.Pow(Pos(Mathf.Cos(f + Mathf.PI + 0.75f)), 1.6f) + 8f * Pos(Mathf.Sin(f + Mathf.PI - 1.9f)));
            // ayak: basarken burun yukarı (topuk), itişte burun aşağı
            o.rot["foot.L"] = Rx(-14f * s + 10f * Pos(-c)) * Rz(-LegIn);
            o.rot["foot.R"] = Rx(14f * s + 10f * Pos(c)) * Rz(LegIn);
            // kollar bacaklara ters; dirsek öndeyken daha bükük
            // Salınım omuzdan gelir; dirsek hep hafif bükük, kol öne gelirken biraz geç ve az bükülür (sarkaç gecikmesi).
            float sl = Mathf.Sin(f - 0.35f);
            o.rot["upper_arm.L"] = Rx(22f * sl) * Rz(ArmDownWalk);
            o.rot["upper_arm.R"] = Rx(-22f * sl) * Rz(-ArmDownWalk);
            o.rot["forearm.L"] = Rx(-13f - 7f * (1f - Mathf.Sin(f - 0.8f)) * 0.5f);
            o.rot["forearm.R"] = Rx(-13f - 7f * (1f + Mathf.Sin(f - 0.8f)) * 0.5f);
            o.rot["shoulder.L"] = Ry(-3f * sl);
            o.rot["shoulder.R"] = Ry(-3f * sl);
            // kalça: yana ağırlık aktarımı (basan bacağa doğru yuvarlanma) ve hafif dönme
            o.rot["spine"] = Ry(6f * s) * Rz(-3f * c);
            o.rot["spine.003"] = Ry(-8f * s) * Rx(3f) * Rz(2f * c);
            o.rot["spine.006"] = Ry(3f * s);
            o.hipsUp = 0.035f * Mathf.Cos(2f * f) - 0.03f;
            o.hipsSide = 0.025f * c;
            return o;
        }

        static Pose Run(float p)
        {
            float f = p * Mathf.PI * 2f, s = Mathf.Sin(f), c = Mathf.Cos(f);
            var o = new Pose();
            o.rot["thigh.L"] = Rx(-40f * s - 6f) * Rz(LegIn);
            o.rot["thigh.R"] = Rx(40f * s - 6f) * Rz(-LegIn);
            o.rot["shin.L"] = Rx(15f + 85f * Mathf.Pow(Pos(Mathf.Cos(f + 0.5f)), 1.4f));
            o.rot["shin.R"] = Rx(15f + 85f * Mathf.Pow(Pos(Mathf.Cos(f + Mathf.PI + 0.5f)), 1.4f));
            o.rot["foot.L"] = Rx(-18f * s + 12f * Pos(-c)) * Rz(-LegIn);
            o.rot["foot.R"] = Rx(18f * s + 12f * Pos(c)) * Rz(LegIn);
            // kollar: geniş salınım, gövdeden açık; dirsek öne gelince ~95°, arkada ~45°
            // Salınım omuzdan; dirsek ~80°'de sabit kalır (koşucu kolu), sadece birkaç derece oynar.
            float sr = Mathf.Sin(f - 0.25f);
            o.rot["upper_arm.L"] = Rx(38f * sr) * Rz(ArmDownRun);
            o.rot["upper_arm.R"] = Rx(-38f * sr) * Rz(-ArmDownRun);
            o.rot["forearm.L"] = Ry(18f) * Rx(-82f + 8f * sr);
            o.rot["forearm.R"] = Ry(-18f) * Rx(-82f - 8f * sr);
            o.rot["shoulder.L"] = Ry(-5f * sr);
            o.rot["shoulder.R"] = Ry(-5f * sr);
            o.rot["spine"] = Ry(9f * s) * Rx(10f);
            o.rot["spine.003"] = Ry(-12f * s);
            o.rot["spine.006"] = Rx(-6f) * Ry(4f * s);
            o.hipsUp = 0.06f * Mathf.Cos(2f * f) - 0.07f;
            o.hipsSide = 0.015f * c;
            return o;
        }

        static Pose Idle(float p)
        {
            float f = p * Mathf.PI * 2f, s = Mathf.Sin(f);
            var o = new Pose();
            o.rot["upper_arm.L"] = Rx(2f * s) * Rz(ArmDownIdle);
            o.rot["upper_arm.R"] = Rx(-2f * s) * Rz(-ArmDownIdle);
            o.rot["forearm.L"] = Rx(-14f);
            o.rot["forearm.R"] = Rx(-14f);
            o.rot["spine.003"] = Rx(1.5f * s);
            o.rot["spine.006"] = Ry(4f * Mathf.Sin(f * 0.5f));
            o.rot["thigh.L"] = Rx(-2f) * Rz(LegIn);
            o.rot["thigh.R"] = Rx(2f) * Rz(-LegIn);
            o.rot["foot.L"] = Rz(-LegIn);
            o.rot["foot.R"] = Rz(LegIn);
            o.hipsUp = 0.006f * s;
            return o;
        }

        [MenuItem("GrandBazaar/Karakter/Animasyonları ve Seti Üret")]
        public static void Build()
        {
            Directory.CreateDirectory(OutDir);
            var rig = LoadRig(ModelDir + "male01_1.fbx");
            try
            {
                var idle = MakeClip("Karakter_Bekleme", rig, 4.0f, Idle);
                var walk = MakeClip("Karakter_Yurume", rig, 0.85f, Walk);   // ~1,4 m/s'de ayak kaymasın
                var run = MakeClip("Karakter_Kosma", rig, 0.66f, Run);
                var ctrl = MakeController(idle, walk, run);
                MakeSet(ctrl);
                Debug.Log("[Karakter] Bekleme, yürüme, koşma klipleri ve Animator kuruldu: " + OutDir);
            }
            finally { UnityEngine.Object.DestroyImmediate(rig.root); }
        }

        static Rig LoadRig(string path)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var r = new Rig { root = (GameObject)UnityEngine.Object.Instantiate(src) };
            r.root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            r.root.transform.localScale = Vector3.one;
            foreach (var t in r.root.GetComponentsInChildren<Transform>())
            {
                if (t == r.root.transform) continue;
                r.bones[t.name] = t;
                r.restLocal[t.name] = t.localRotation;
                r.restWorld[t.name] = t.rotation;
                r.restPos[t.name] = t.localPosition;
                r.path[t.name] = AnimationUtility.CalculateTransformPath(t, r.root.transform);
            }
            return r;
        }

        static AnimationClip MakeClip(string name, Rig rig, float length, Func<float, Pose> poseAt)
        {
            int n = Mathf.RoundToInt(length * Fps);
            var curves = new Dictionary<string, AnimationCurve[]>();   // kemik → x,y,z,w
            var hips = new AnimationCurve[3] { new AnimationCurve(), new AnimationCurve(), new AnimationCurve() };
            var animated = new HashSet<string>();
            for (int i = 0; i <= n; i++) foreach (var k in poseAt(i / (float)n).rot.Keys) animated.Add(k);

            for (int i = 0; i <= n; i++)
            {
                float t = i / Fps * (length * Fps / n);
                var pose = poseAt(i / (float)n);
                foreach (var bone in animated)
                {
                    if (!rig.bones.ContainsKey(bone)) continue;
                    Quaternion q = pose.rot.TryGetValue(bone, out var d) ? d : Quaternion.identity;
                    Quaternion w = rig.restWorld[bone];
                    Quaternion local = rig.restLocal[bone] * (Quaternion.Inverse(w) * q * w);
                    if (!curves.TryGetValue(bone, out var c))
                        curves[bone] = c = new[] { new AnimationCurve(), new AnimationCurve(), new AnimationCurve(), new AnimationCurve() };
                    c[0].AddKey(t, local.x); c[1].AddKey(t, local.y); c[2].AddKey(t, local.z); c[3].AddKey(t, local.w);
                }
                Vector3 hp = rig.restPos["spine"] + Vector3.up * pose.hipsUp + Vector3.right * pose.hipsSide;
                // Zemine oturtma klibin içine işlenir: pozu iskelete uygula, en alttaki ayak noktasını ölç,
                // kalçayı o kadar indir/kaldır (zemin düz; oyunda karede ek hesap gerekmez).
                hp.y += GroundCorrection(rig, curves, i, hp);
                hips[0].AddKey(t, hp.x); hips[1].AddKey(t, hp.y); hips[2].AddKey(t, hp.z);
            }

            var clip = new AnimationClip { name = name, frameRate = Fps };
            foreach (var kv in curves)
            {
                string p = rig.path[kv.Key];
                string[] comp = { "x", "y", "z", "w" };
                for (int j = 0; j < 4; j++)
                {
                    Smooth(kv.Value[j]);
                    clip.SetCurve(p, typeof(Transform), "localRotation." + comp[j], kv.Value[j]);
                }
            }
            string hp2 = rig.path["spine"];
            for (int j = 0; j < 3; j++)
            {
                Smooth(hips[j]);
                clip.SetCurve(hp2, typeof(Transform), "localPosition." + "xyz"[j], hips[j]);
            }
            clip.EnsureQuaternionContinuity();
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            string path = OutDir + name + ".anim";
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing != null) { EditorUtility.CopySerialized(clip, existing); EditorUtility.SetDirty(existing); return existing; }
            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        const float SoleBelowBoneEnds = -0.008f;
        static readonly string[] FootEnds = { "heel.02.L_end", "heel.02.R_end", "toe.L_end", "toe.R_end" };

        /// <summary>i. örnekteki pozda ayak tabanının y=0'a gelmesi için kalçaya eklenecek yükseklik.</summary>
        static float GroundCorrection(Rig rig, Dictionary<string, AnimationCurve[]> curves, int i, Vector3 hipsPos)
        {
            foreach (var kv in curves)
            {
                var c = kv.Value;
                var k = c[0].keys[i];
                rig.bones[kv.Key].localRotation = new Quaternion(c[0].keys[i].value, c[1].keys[i].value, c[2].keys[i].value, c[3].keys[i].value);
            }
            rig.bones["spine"].localPosition = hipsPos;
            float minY = float.MaxValue;
            foreach (var n in FootEnds) minY = Mathf.Min(minY, rig.bones[n].position.y);
            float corr = -(minY + SoleBelowBoneEnds);
            // iskeleti dinlenme pozuna geri al
            foreach (var kv in curves) rig.bones[kv.Key].localRotation = rig.restLocal[kv.Key];
            rig.bones["spine"].localPosition = rig.restPos["spine"];
            return corr;
        }

        static void Smooth(AnimationCurve c)
        {
            for (int i = 0; i < c.length; i++) c.SmoothTangents(i, 0f);
        }

        static AnimatorController MakeController(AnimationClip idle, AnimationClip walk, AnimationClip run)
        {
            string path = OutDir + "Karakter.controller";
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (ctrl == null) ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            // temiz kur
            foreach (var p in ctrl.parameters) ctrl.RemoveParameter(p);
            var sm = ctrl.layers[0].stateMachine;
            foreach (var st in sm.states) sm.RemoveState(st.state);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            var state = ctrl.CreateBlendTreeInController("Hareket", out BlendTree tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(idle, 0f);
            tree.AddChild(walk, 1.4f);
            tree.AddChild(run, 3.4f);
            sm.defaultState = state;
            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            return ctrl;
        }

        static void MakeSet(AnimatorController ctrl)
        {
            string path = OutDir + "KarakterSeti.asset";
            var set = AssetDatabase.LoadAssetAtPath<CharacterSet>(path);
            if (set == null) { set = ScriptableObject.CreateInstance<CharacterSet>(); AssetDatabase.CreateAsset(set, path); }
            var list = new List<GameObject>();
            foreach (var g in AssetDatabase.FindAssets("male t:GameObject", new[] { ModelDir.TrimEnd('/') }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (p.EndsWith(".fbx")) list.Add(AssetDatabase.LoadAssetAtPath<GameObject>(p));
            }
            list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            set.models = list.ToArray();
            set.yOffset = 0f;                 // klipler ayağı köke oturtur (iskelet male01'e göre)
            // Bacak boyu farklı modeller (male03) o iskelete göre havada/gömülü kalır: model başına
            // bekleme pozundaki gerçek taban (ayakkabı ağı) ölçülür ve fark modelLift'e yazılır.
            var idleClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(OutDir + "Karakter_Bekleme.anim");
            set.modelLift = new float[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                var go = (GameObject)UnityEngine.Object.Instantiate(list[i]);
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                go.transform.localScale = Vector3.one * set.scale;
                idleClip.SampleAnimation(go, 0f);
                go.transform.position = Vector3.zero;
                float minY = float.MaxValue;
                foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    var m = new UnityEngine.Mesh();
                    smr.BakeMesh(m, true);
                    foreach (var v in m.vertices) minY = Mathf.Min(minY, smr.transform.TransformPoint(v).y);
                    UnityEngine.Object.DestroyImmediate(m);
                }
                set.modelLift[i] = minY < 1f ? -minY : 0f;
                UnityEngine.Object.DestroyImmediate(go);
            }
            set.contactShadow = MakeContactShadow();
            set.soleBelowBoneEnds = -0.008f;
            set.controller = ctrl;
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Ayak altı temas gölgesi: yumuşak kenarlı koyu daire (saydam, ışıksız). Çarşı içinde gerçek gölge yok.</summary>
        static Material MakeContactShadow()
        {
            string texPath = OutDir + "TemasGolgesi.png";
            const int N = 64;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    a = Mathf.Sqrt(a * a * (3f - 2f * a));
                    tex.SetPixel(x, y, new Color(0, 0, 0, a));
                }
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath);
            var ti = (TextureImporter)AssetImporter.GetAtPath(texPath);
            ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.mipmapEnabled = false;
            ti.SaveAndReimport();

            string matPath = OutDir + "TemasGolgesi.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(mat, matPath); }
            mat.shader = Shader.Find("Universal Render Pipeline/Unlit");
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            mat.SetColor("_BaseColor", new Color(0, 0, 0, 0.8f));
            mat.SetFloat("_Surface", 1); mat.SetFloat("_Blend", 0);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = 3000;
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
