using MemoryPack;

namespace HNSW;

[MemoryPackable]
public partial class Node
{
    public int Id;

    [MemoryPackIgnore]
    public object OutEdgesLock { get; } = new();

    [MemoryPackIgnore]
    public object InEdgesLock { get; } = new();

    public List<List<int>> OutEdges { get; set; } = new();

    public List<List<int>> InEdges { get; set; } = new();

    public int MaxLayer => OutEdges.Count - 1;

    public void Serialize(Stream stream)
    {
    }
}