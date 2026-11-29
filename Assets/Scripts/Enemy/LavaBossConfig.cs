using System;
[Serializable]
public sealed class LavaBossConfig
{
    public float maxHP = 1000, maxStructure = 100, breakDuration = 2.6f, vulnerability = 1.8f;
    public float walkSpeed = 2.3f, rushSpeed = 6.5f, reach = 2.15f, eruptionRadius = 4.2f;
    public float phaseTwoSpeed = 1.12f, structureRegen = 5, regenDelay = 4;
    public float grabCooldown = 15f, grabWindup = .70f, grabLungeDuration = .32f;
    public float grabLungeSpeed = 11.5f, grabRadius = 1.50f;
}
