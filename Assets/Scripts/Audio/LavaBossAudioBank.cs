using UnityEngine;

[CreateAssetMenu(menuName = "Zenith/Audio/Lava Boss Audio Bank")]
public sealed class LavaBossAudioBank : ScriptableObject
{
    public AudioClip[] swings, pillarShatter, footsteps;
    public AudioClip slamImpact, aoeCharge, aoeExplode, phaseTwoAwaken, structureBreak, defeat;
    public AudioClip lavaAmbient;
}
