using UnityEngine;
using UnityEngine.VFX;
using System;

[VFXType(VFXTypeAttribute.Usage.GraphicsBuffer)]
public struct BoidData
{
    public Vector3 position;
    public Vector3 velocity;
    public int species;
}

public struct ObstacleData //obsolete
{
    public Vector3 position;
    public Vector3 size;
    public int type;
}