using UnityEngine;
using UnityEngine.UI;

namespace Yamamoto.Integration
{
    /// <summary>粒子の位置と寿命はParticleSystemで管理し、Overlay Canvasの背景と文字の間に描く。</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class TitleMist : MaskableGraphic
    {
        private readonly ParticleSystem.Particle[] particles = new ParticleSystem.Particle[100];
        private readonly System.Random random = new System.Random(731);
        private ParticleSystem fog;
        private Material mistMaterial, glowMaterial;
        private Sprite smoke;
        private int quantity;

        public override Texture mainTexture => smoke ? smoke.texture : Texture2D.whiteTexture;

        public void Initialize(Sprite sprite, Shader shader)
        {
            raycastTarget = false;
            smoke = sprite;
            mistMaterial = new Material(shader);
            material = mistMaterial;
            var rect = sprite.rect;
            mistMaterial.SetVector("_Region", new Vector4(rect.x / sprite.texture.width, rect.y / sprite.texture.height,
                rect.width / sprite.texture.width, rect.height / sprite.texture.height));

            fog = gameObject.AddComponent<ParticleSystem>();
            fog.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = fog.main;
            main.maxParticles = particles.Length;
            main.useUnscaledTime = true;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.playOnAwake = false;
            var emission = fog.emission;
            emission.enabled = false;
            var shape = fog.shape;
            shape.enabled = false;
            GetComponent<ParticleSystemRenderer>().enabled = false;
        }

        // 同じシェーダーで暖色光だけを装飾枠より前面のImageに描画。
        public void BindLanternGlow(Image image)
        {
            glowMaterial = new Material(mistMaterial.shader);
            glowMaterial.SetFloat("_GlowOnly", 1);
            image.material = glowMaterial;
        }

        public void SetFog(Color tint, float opacity, int count, float speed, float clearing, Vector2 feet, float scale)
        {
            if (!fog.isPlaying) fog.Play();
            var main = fog.main;
            main.simulationSpeed = speed;
            tint.a = opacity;
            color = tint;
            mistMaterial.SetFloat("_Clearing", clearing);
            mistMaterial.SetFloat("_Opacity", opacity);
            mistMaterial.SetVector("_Feet", new Vector4(feet.x, feet.y, scale, 0));
            int target = Mathf.Clamp(count, 0, particles.Length);
            int alive = fog.particleCount;
            if (target < alive)
            {
                fog.GetParticles(particles);
                fog.SetParticles(particles, target);
            }
            for (int i = alive; i < target; i++)
            {
                float x = Range(-1060, 1060);
                float y = i % 3 == 0 ? Range(-580, -350) : Range(-580, 580);
                float life = Range(16f, 28f);
                var puff = new ParticleSystem.EmitParams
                {
                    position = new Vector3(x, y, 0),
                    velocity = new Vector3(Range(-22, 22), Range(-5, 7), 0),
                    startSize = Range(540, 1040),
                    startLifetime = life
                };
                fog.Emit(puff, 1);
            }
            // 初期表示のみ寿命をずらして、画面全体が同時に明滅するのを防ぐ。
            if (quantity == 0 && target > 0)
            {
                int n = fog.GetParticles(particles);
                for (int i = 0; i < n; i++) particles[i].remainingLifetime *= Range(0.05f, 0.95f);
                fog.SetParticles(particles, n);
            }
            quantity = target;
            SetVerticesDirty();
        }

        private float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (!fog) return;
            // 最初の四角形は静かな周辺減光と足元の影。
            Quad(mesh, Vector2.zero, 960, 540, new Color(color.r, color.g, color.b, 1), -2);
            int n = fog.GetParticles(particles);
            for (int i = 0; i < n; i++)
            {
                var p = particles[i];
                float age = 1 - p.remainingLifetime / p.startLifetime;
                var tint = color;
                tint.a *= Mathf.Sin(age * Mathf.PI);
                Vector2 at = p.position;
                at.y += 32 * Mathf.Sin(age * 7 + p.startSize);
                Quad(mesh, at, p.startSize * 0.5f, p.startSize * 0.21f, tint, 0);
            }
        }

        private static void Quad(VertexHelper mesh, Vector2 at, float x, float y, Color32 tint, float u)
        {
            int i = mesh.currentVertCount;
            mesh.AddVert(at + new Vector2(-x, -y), tint, new Vector2(u, 0));
            mesh.AddVert(at + new Vector2(-x, y), tint, new Vector2(u, 1));
            mesh.AddVert(at + new Vector2(x, y), tint, new Vector2(u + 1, 1));
            mesh.AddVert(at + new Vector2(x, -y), tint, new Vector2(u + 1, 0));
            mesh.AddTriangle(i, i + 1, i + 2);
            mesh.AddTriangle(i, i + 2, i + 3);
        }

        protected override void OnDisable()
        {
            quantity = 0;
            base.OnDisable();
        }

        protected override void OnDestroy()
        {
            if (mistMaterial) Destroy(mistMaterial);
            if (glowMaterial) Destroy(glowMaterial);
            base.OnDestroy();
        }
    }
}
