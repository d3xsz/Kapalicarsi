using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Hodaart Low Poly Character Collection 3 (10 karakter, Humanoid/Mixamo iskelet, hazır animasyonlar) ile
    /// karakter setini kurar:
    /// - Animator: hızla karışan blend tree (Speed: 0 Idle, 1,4 Walking, 3,4 Running). Klipler yerinde (root motion yok).
    ///   Yürüme/koşma klip hızı adım uzunluğu ölçülerek oyundaki hıza eşitlenir (ayak kaymasın).
    /// - Ölçek: ortalama boy 1,8 m olacak şekilde; model başına taban farkı (modelLift) bekleme pozunda ölçülür.
    /// - KarakterSeti.asset güncellenir (Player/NPC/Bot prefabları bu seti kullanır).
    /// Menü: GrandBazaar → Karakter → Hodaart Setini Kur
    /// </summary>
    public static class HodaartSetBuilder
    {
        const string Root = "Assets/_Project/Hodaart/HodaartLowPolyCharacterCollection3/";
        const string OutDir = "Assets/_Project/Art/Characters/";
        const float TargetHeight = 1.8f;
        const float WalkSpeed = 1.4f, RunSpeed = 3.4f;

        [MenuItem("GrandBazaar/Karakter/Hodaart Setini Kur")]
        public static void Build()
        {
            var idle = Clip("Idle");
            var walk = Clip("Walking");
            var run = Clip("Running");
            if (idle == null || walk == null || run == null) { Debug.LogError("[Hodaart] Animasyonlar bulunamadı."); return; }

            var prefabs = new List<GameObject>();
            foreach (string g in AssetDatabase.FindAssets("t:Prefab", new[] { Root + "Prefabs" }))
                prefabs.Add(AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g)));
            prefabs.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

            // önce ölçüm için tek hızlı (zaman ölçeği 1) kontrolcü
            var ctrl = MakeController(idle, walk, run, 1f, 1f);

            // boy ve taban (bekleme pozu), adım hızları (ilk model)
            var heights = new List<float>();
            var mins = new List<float>();
            float walkV = 0, runV = 0;
            for (int i = 0; i < prefabs.Count; i++)
            {
                var go = (GameObject)Object.Instantiate(prefabs[i]);
                go.transform.SetPositionAndRotation(new Vector3(0, -500, 0), Quaternion.identity);
                var anim = go.GetComponent<Animator>();
                anim.runtimeAnimatorController = ctrl;
                anim.applyRootMotion = false;
                Sample(go, idle, 0.5f);
                MeshY(go, out float minY, out float maxY);
                heights.Add(maxY - minY);
                mins.Add(minY + 500f);
                if (i == 0)
                {
                    walkV = StrideSpeed(go, anim, walk);
                    runV = StrideSpeed(go, anim, run);
                }
                Object.DestroyImmediate(go);
            }
            StopSampling();
            float avgH = 0; foreach (var h in heights) avgH += h; avgH /= heights.Count;
            float scale = TargetHeight / avgH;
            // ölçülen adım hızları ölçeksiz (model biriminde); oyundaki hız için ölçekle çarp
            float walkScale = Mathf.Clamp(WalkSpeed / Mathf.Max(0.1f, walkV * scale), 0.5f, 2f);
            // koşmada havada geçen faz yüzünden ölçüm hızı düşük çıkar; telaşlı görünmesin diye en fazla x1,25
            float runScale = Mathf.Clamp(RunSpeed / Mathf.Max(0.1f, runV * scale), 0.8f, 1.25f);
            ctrl = MakeController(idle, walk, run, walkScale, runScale);

            string setPath = OutDir + "KarakterSeti.asset";
            var set = AssetDatabase.LoadAssetAtPath<CharacterSet>(setPath);
            if (set == null) { set = ScriptableObject.CreateInstance<CharacterSet>(); AssetDatabase.CreateAsset(set, setPath); }
            set.models = prefabs.ToArray();
            set.controller = ctrl;
            set.scale = scale;
            set.yOffset = 0f;
            set.soleBelowBoneEnds = 0f;
            set.modelLift = new float[prefabs.Count];
            for (int i = 0; i < prefabs.Count; i++) set.modelLift[i] = -mins[i] * scale;
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();

            string hs = string.Join(", ", heights.ConvertAll(h => (h * scale).ToString("0.00")));
            Debug.Log($"[Hodaart] {prefabs.Count} karakter. Ölçek {scale:0.000} (ortalama ham boy {avgH:0.00} m). Oyundaki boylar: {hs}. " +
                      $"Adım hızı (ölçekli): yürüme {walkV * scale:0.00} m/s -> klip hızı x{walkScale:0.00}, koşma {runV * scale:0.00} m/s -> x{runScale:0.00}.");
        }

        static AnimationClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AnimationClip>(Root + "Animations/" + name + ".anim");

        static AnimatorController MakeController(AnimationClip idle, AnimationClip walk, AnimationClip run, float walkScale, float runScale)
        {
            string path = OutDir + "KarakterHodaart.controller";
            AssetDatabase.DeleteAsset(path);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            var sm = ctrl.layers[0].stateMachine;
            var state = sm.AddState("Hareket");
            var tree = new BlendTree { name = "Hiz", blendType = BlendTreeType.Simple1D, blendParameter = "Speed", useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(tree, ctrl);
            tree.AddChild(idle, 0f);
            tree.AddChild(walk, WalkSpeed);
            tree.AddChild(run, RunSpeed);
            var ch = tree.children;
            ch[1].timeScale = walkScale;
            ch[2].timeScale = runScale;
            tree.children = ch;
            state.motion = tree;
            sm.defaultState = state;
            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            return ctrl;
        }

        /// <summary>Humanoid klibi düzenleyicide örnekler (AnimationMode; Animator.Update düzenleyicide pozu oynatmıyor).</summary>
        static void Sample(GameObject go, AnimationClip clip, float t)
        {
            bool started = !AnimationMode.InAnimationMode();
            if (started) AnimationMode.StartAnimationMode();
            AnimationMode.BeginSampling();
            AnimationMode.SampleAnimationClip(go, clip, t);
            AnimationMode.EndSampling();
            if (started) { /* örneklenen poz okunduktan sonra durdurulur */ }
        }

        static void StopSampling()
        {
            if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
        }

        static void MeshY(GameObject go, out float minY, out float maxY)
        {
            minY = float.MaxValue; maxY = float.MinValue;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var m = new Mesh();
                smr.BakeMesh(m, true);
                foreach (var v in m.vertices)
                {
                    float y = smr.transform.TransformPoint(v).y;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
                Object.DestroyImmediate(m);
            }
        }

        /// <summary>
        /// Yerinde yürüyen klipte ayağın gövdeye göre ileri-geri gidişinden yer hızı:
        /// basma sırasında ayak, vücut hızında geriye kayar -> hız ≈ ayak ileri-geri aralığı / yarım döngü.
        /// </summary>
        static float StrideSpeed(GameObject go, Animator anim, AnimationClip clip)
        {
            var foot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            float cycle = clip.length, minZ = float.MaxValue, maxZ = float.MinValue;
            for (int i = 0; i < 60; i++)
            {
                Sample(go, clip, cycle * i / 60f);
                float z = Vector3.Dot(foot.position - hips.position, go.transform.forward);
                minZ = Mathf.Min(minZ, z); maxZ = Mathf.Max(maxZ, z);
            }
            return (maxZ - minZ) / (cycle * 0.5f);
        }
    }
}
