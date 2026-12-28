using UnityEngine;
using UnityEngine.Audio;

namespace Yamamoto.Integration
{
    public sealed class CrowSettings : ScriptableObject
    {
        [Range(0f, 1f), Tooltip("安全圏外の敵のうちCrowに変更する割合。0で無効")]
        public float ratio = 0.2f; 
        public float boxColliderScale = 4;
        public float circleColliderScale = 2;
        public float groundOffset = 1.8f;
        public EnemyShooting template;
        public GameObject visual;
        public AudioClip damaged, death, say;
        public AudioMixerGroup output;
    }
}
