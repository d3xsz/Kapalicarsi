using UnityEngine;

namespace GrandBazaar
{
    /// <summary>Karakter görünüm seti: modeller (aynı iskelet), Animator ve ölçek. CharacterVisual kullanır.</summary>
    [CreateAssetMenu(menuName = "GrandBazaar/Karakter Seti")]
    public class CharacterSet : ScriptableObject
    {
        public GameObject[] models;
        public RuntimeAnimatorController controller;
        [Tooltip("Modelin ölçeği (ham model ~2,8 m; oyunda ~1,8 m).")]
        public float scale = 0.645f;
        [Tooltip("Başlangıç yükseklik kaydırması (m). Ayaklar her karede ayrıca zemine oturtulur.")]
        public float yOffset = 0f;
        [Tooltip("Ayak tabanının, ayak kemiği uçlarına göre yüksekliği (model biriminde; ölçülen -0,008).")]
        public float soleBelowBoneEnds = -0.008f;
        [Tooltip("Model başına ek yükseklik (m, ölçekli): bacak boyu farklı modellerin tabanını zemine indirir. Üretici doldurur.")]
        public float[] modelLift;
        [Tooltip("Ayak altı temas gölgesi malzemesi (boşsa gölge yok).")]
        public Material contactShadow;
        public Vector2 contactShadowSize = new Vector2(0.6f, 0.75f);
    }
}
