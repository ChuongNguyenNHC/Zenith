using UnityEngine;
public interface IEnemyAttackSource
{
    void TakeParryStagger(Vector3 pushDirection);
    void OpenCounterPunishWindow(float punishDuration);
}
