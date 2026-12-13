using UnityEngine;

/// <summary>
/// Marker placed on exact non-blocking trigger MeshColliders (isTrigger = true) that mirror
/// shadow-casting foliage canopies, roof eaves, arches, and rock overhangs 1:1 with their real
/// 3D meshes. SunExposureSensor tests these exact trigger meshes alongside solid colliders so
/// dynamic directional shadows match gameplay shade pixel-for-pixel without ever blocking movement
/// or causing mid-air jump stepping.
/// </summary>
[DisallowMultipleComponent]
public sealed class SunShadeMeshCaster : MonoBehaviour
{
}
