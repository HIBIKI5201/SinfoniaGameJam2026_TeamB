using UnityEngine;
using UnityEngine.Audio;

public sealed class AdultSkeletonSettings : ScriptableObject
{
    [Range(0f, 1f), Tooltip("安全圏外の敵のうちCrowに変更する割合。0で無効")]
    public float ratio = 0.6f;
    public float boxColliderScale = 4;
    public float circleColliderScale = 2;
    public float groundOffset = 1.8f;
    public EnemyShooting template;
    public GameObject visual;
    public AudioClip damaged, death;
    public AudioMixerGroup output;
}

