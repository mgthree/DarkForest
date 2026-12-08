using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class DepthSlice
{
    [Range(-29, 29)] public int depthOffset;
    public Texture2D alphaMask;
    [Range(0, 3)] public int material;
}

[CreateAssetMenu(menuName = "Abnormality/深度图章", fileName = "DepthStamp")]
public sealed class DepthStamp : ScriptableObject
{
    [SerializeField, Min(1)] private int pixelsPerCell = 4;
    [SerializeField] private List<DepthSlice> sections = new List<DepthSlice>();

    public int PixelsPerCell => Mathf.Max(1, pixelsPerCell);
    public IReadOnlyList<DepthSlice> Sections => sections;

    public Vector2 SizeInCells
    {
        get
        {
            Vector2 size = Vector2.zero;
            foreach (DepthSlice section in sections)
                if (section?.alphaMask != null)
                    size = Vector2.Max(size, new Vector2(section.alphaMask.width, section.alphaMask.height));
            return size / PixelsPerCell;
        }
    }
}

[Serializable]
public struct StampInstance
{
    public DepthStamp definition;
    public Vector2Int origin;
    [Range(0, 29)] public int baseDepth;
    public bool flipX;
}
