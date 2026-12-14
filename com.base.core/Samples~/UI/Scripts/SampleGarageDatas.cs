using System;
using UnityEngine;

/// <summary>One thing of the sample garage (a car, a wheel, a paint). color tints its placeholder picture.</summary>
[Serializable]
public class SampleGarageItem : ItemData
{
    public Color color = Color.white;
}

/// <summary>
/// One tab of the sample garage: the cars, the wheels and the paints are three assets of this one class. current is
/// the one in use. Add each asset to GameDatasConfig: Base saves what the player owns under the asset's name.
/// </summary>
public class SampleGarageDatas : ItemDatas<SampleGarageItem>
{
}
