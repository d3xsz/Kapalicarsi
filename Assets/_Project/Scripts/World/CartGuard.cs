using UnityEngine;

namespace GrandBazaar
{
    /// <summary>
    /// Para arabasının güvenliği: atış ışını bunu bulursa vurulan güvenliğin sırası host'a gider.
    /// Model kurulunca lacivert çelik yelek ve kasket giydirir (kalabalıktan ayırt edilsin).
    /// </summary>
    public class CartGuard : MonoBehaviour
    {
        public int index;

        GameObject dressed;

        void LateUpdate()
        {
            var vis = GetComponent<CharacterVisual>();
            if (vis == null || vis.Model == null || vis.Model == dressed) return;
            dressed = vis.Model;
            Dress(dressed);
        }

        public static void Dress(GameObject model)
        {
            var anim = model.GetComponent<Animator>();
            Transform head = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            if (head == null) return;
            // yelek: göğüs kemiğine bağlı, model boyuna göre; önde altın rozet, arkada şerit
            Transform chest = anim.GetBoneTransform(HumanBodyBones.Chest);
            if (chest == null) chest = anim.GetBoneTransform(HumanBodyBones.Spine);
            if (chest != null)
            {
                Transform v = Attach(chest, "Yelek", model.transform, chest.position + model.transform.forward * VestZ);
                SimpleProp.Add(v, PrimitiveType.Cylinder, new Vector3(0, VestY, 0), new Vector3(VestW, VestH * 0.5f, VestD), "M_Guvenlik");
                SimpleProp.Add(v, PrimitiveType.Cylinder, new Vector3(0, VestY - VestH * 0.34f, 0), new Vector3(VestW + 0.015f, 0.022f, VestD + 0.015f), "M_ParaDemir");
                SimpleProp.Add(v, PrimitiveType.Cube, new Vector3(0.075f, VestY + VestH * 0.2f, VestD * 0.47f), new Vector3(0.055f, 0.055f, 0.02f), "M_SandikIsaret", Quaternion.Euler(0, 12, 45));
                SimpleProp.Add(v, PrimitiveType.Cube, new Vector3(0, VestY + VestH * 0.2f, -VestD * 0.5f), new Vector3(0.2f, 0.035f, 0.015f), "M_SandikIsaret");
            }
            // kasket: kafa kemiğine bağlı, dünya ölçüsünde kurulur
            Transform cap = Attach(head, "Kasket", model.transform, head.position + Vector3.up * 0.3f - model.transform.forward * 0.015f);
            cap.localScale *= 1.18f;
            SimpleProp.Add(cap, PrimitiveType.Cylinder, new Vector3(0, 0.03f, 0), new Vector3(0.25f, 0.045f, 0.27f), "M_Guvenlik");
            SimpleProp.Add(cap, PrimitiveType.Cylinder, new Vector3(0, 0.085f, 0), new Vector3(0.3f, 0.015f, 0.32f), "M_Guvenlik");
            SimpleProp.Add(cap, PrimitiveType.Cylinder, new Vector3(0, -0.005f, 0.08f), new Vector3(0.23f, 0.008f, 0.24f), "M_ParaDemir");
            SimpleProp.Add(cap, PrimitiveType.Cube, new Vector3(0, 0.035f, 0.14f), new Vector3(0.05f, 0.05f, 0.012f), "M_SandikIsaret", Quaternion.Euler(0, 0, 45));
        }

        const float VestW = 0.43f, VestD = 0.41f, VestH = 0.4f, VestY = 0.04f, VestZ = 0.008f;

        /// <summary>Kemiğe bağlı, dünya ölçüsünde boş parça.</summary>
        static Transform Attach(Transform bone, string name, Transform body, Vector3 at)
        {
            var t = new GameObject(name).transform;
            t.SetParent(bone, false);
            t.SetPositionAndRotation(at, body.rotation);
            Vector3 ls = bone.lossyScale;
            t.localScale = new Vector3(1f / ls.x, 1f / ls.y, 1f / ls.z);
            return t;
        }
    }
}
