using UnityEngine;

[CreateAssetMenu(menuName = "Zenith/Audio/Combat Audio Bank")]
public sealed class CombatAudioBank : ScriptableObject
{
    public AudioClip[] lightHits, heavyHits, critCounters, parryClangs, blocks, dodges, swings;
    public AudioClip guardBreak, playerHurt, runFootstepLoop;
}
