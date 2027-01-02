using UnityEngine;

namespace Yamamoto.Integration
{
    /// <summary>外周のメッシュを、表示している部品と一緒に破棄する。</summary>
    internal sealed class OuterMapMesh : MonoBehaviour
    {
        public Mesh Mesh { get; set; }

        private void OnDestroy() => Destroy(Mesh);
    }
}
