using System;
[Serializable]
public sealed class LavaBossConfig
{
    public float maxHP = 1450, maxStructure = 135, breakDuration = 2.4f, vulnerability = 1.65f;
    public float walkSpeed = 2.3f, rushSpeed = 6.5f, reach = 2.15f, eruptionRadius = 4.2f;
    public float phaseTwoSpeed = 1.22f, structureRegen = 7f, regenDelay = 3.2f;
    public float grabCooldown = 12f, grabWindup = .70f, grabLungeDuration = .32f;
    public float grabLungeSpeed = 11.5f, grabRadius = 1.50f;
}
