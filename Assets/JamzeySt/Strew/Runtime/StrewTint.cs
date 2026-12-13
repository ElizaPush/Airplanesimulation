using UnityEngine;

namespace JamzeySt.Strew
{
    [ExecuteAlways, DisallowMultipleComponent, AddComponentMenu("Strew/Strew Tint")]
    public sealed class StrewTint : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static MaterialPropertyBlock s_Block;

        [SerializeField] Color m_Color = Color.white;

        public Color Color
        {
            get => m_Color;
            set { m_Color = value; Apply(); }
        }

        void OnEnable() => Apply();
        void OnValidate() => Apply();
        void OnDisable() => Clear();

        public void Apply()
        {
            if (!isActiveAndEnabled) return;
            s_Block ??= new MaterialPropertyBlock();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    r.GetPropertyBlock(s_Block, i);
                    if (m.HasProperty(BaseColorId)) s_Block.SetColor(BaseColorId, m.GetColor(BaseColorId) * m_Color);
                    if (m.HasProperty(ColorId)) s_Block.SetColor(ColorId, m.GetColor(ColorId) * m_Color);
                    r.SetPropertyBlock(s_Block, i);
                }
            }
        }

        void Clear()
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                for (int i = 0; i < r.sharedMaterials.Length; i++)
                    r.SetPropertyBlock(null, i);
        }
    }
}
