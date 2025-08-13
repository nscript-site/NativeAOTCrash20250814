# Native AOT Crash

This is a strange crash case using NativeAOT(TargetFramework is .Net 9.0). Everything is OK in JIT mode. 

ItemSlice is deeper than NodeSlice, but in some conditions, MemoryPackSerializer.Serialize<ItemSlice> will crash while  
MemoryPackSerializer.Serialize<NodeSlice> will not.

```csharp
[MemoryPackable]
public partial class ItemSlice
{
    public List<IndexedHNSWPoint> Items { get; set; } = new List<IndexedHNSWPoint>();

    [MemoryPackIgnore]
    public int Count { get => Items.Count; }
}

[MemoryPackable]
public partial class IndexedHNSWPoint
{
    public int Index;

    public HNSWPoint? Point;
}

[MemoryPackable]
public partial class HNSWPoint
{
    public float[] Data { get; set; } = Array.Empty<float>();

    public string Label { get; set; } = String.Empty;
}

[MemoryPackable]
public partial class NodeSlice
{
    public List<Node> Nodes { get; set; } = new List<Node>();
}

[MemoryPackable]
public partial class Node
{
    public int Id;

    public List<List<int>> OutEdges { get; set; } = new();

    public List<List<int>> InEdges { get; set; } = new();
}
```

Case:

```csharp
public HNSWIndexData Serialize(int sliceMaxCount = 500000, bool enableItemSlices = true, bool enableNodeSlices = true)
    {
        lock(SyncRoot)
        {
            var indexData = new HNSWIndexData();

            var snapshot = new HNSWIndexSnapshot(parameters, data);
            if (snapshot.NeedSlice(sliceMaxCount))
            {
                var slices = snapshot.Slice(sliceMaxCount);
                if(enableItemSlices == true)
                {
                    foreach (var item in slices.Item1)
                    {
                        if (item != null && item.Items.Count > 0)
                        {
                            // maybe crash
                            indexData.ItemSlices.Add(MemoryPackSerializer.Serialize(item));
                        }
                    }
                }

                if(enableNodeSlices == true)
                {
                    foreach (var item in slices.Item2)
                    {
                        if (item != null && item.Nodes.Count > 0)
                        {
                            //Console.WriteLine($"[HNSWIndex] Serialized {item.Nodes.Count} nodes in slice.");
                            indexData.NodeSlices.Add(MemoryPackSerializer.Serialize(item));
                        }
                    }
                }
            }
            indexData.Body = MemoryPackSerializer.Serialize(snapshot);
            return indexData;
        }
    }
```

HNSW.Demo is the full case, run `publish.ps1`, then enter the `dist`folder.

Running  `./HNSW.Demo.exe` will cause a crash.
Running  `./HNSW.Demo.exe 1` will not crash.

Below is the main code in HNSW.Demo:

```csharp
static void CrashTest(string[] args)
{
    bool useAotStub = false;

    if (args.Length > 0) useAotStub = true;

    CrashTest(useAotStub);
}

static void CrashTest(bool useAotStub)
{
    Console.WriteLine($"[RUN CRASH TEST]: useAotStub - {useAotStub}");
    if (useAotStub == true) UseAOTStub();
    PressTest(10000, 20000);    // ok
    PressTest(10000, 1000, false, true);     // ok
    PressTest(10000, 1000, true, false);     // ok when useAotStub = true and crash when useAotStub = false
}

private static void UseAOTStub()
{
    ItemSlice slice = new ItemSlice();
    MemoryPackSerializer.Serialize(slice);
}
```

It will not crash when you invoke UseAOTStub, and crash when you don't invoke it

Stack when crash:

```
0x0
HNSW_Demo!MemoryPack_Core_MemoryPack_MemoryPackWriter_1<System___Canon>__WritePackable<System___Canon>+0x2e
HNSW_Demo!MemoryPack_Core_MemoryPack_MemoryPackWriter_1<System___Canon>__WritePackableSpan<System___Canon>+0x85
HNSW_Demo!HNSW_HNSW_ItemSlice__MemoryPack_IMemoryPackable_HNSW_ItemSlice__Serialize<System___Canon>+0x105 [D:\Projects\20_Private_NScript\NativeAOTCrash20250814\HNSW\obj\Release\net9.0\MemoryPack.Generator\MemoryPack.Generator.MemoryPackGenerator\HNSW.ItemSlice.MemoryPackFormatter.g.cs @ 71]
HNSW_Demo!MemoryPack_Core_MemoryPack_MemoryPackWriter_1<System___Canon>__WriteValue<System___Canon>+0x53
HNSW_Demo!MemoryPack_Core_MemoryPack_MemoryPackSerializer__Serialize_2<System___Canon>+0x342
HNSW_Demo!HNSW_HNSW_HNSWIndex__Serialize_1+0x1de [D:\Projects\20_Private_NScript\NativeAOTCrash20250814\HNSW\HNSWIndex.cs @ 290]
HNSW_Demo!HNSW_Demo_HNSW_Demo_Program___PressTest_g__Save_4_0+0x1eb [D:\Projects\20_Private_NScript\NativeAOTCrash20250814\HNSW.Demo\Program.cs @ 45]
HNSW_Demo!HNSW_Demo_HNSW_Demo_Program__PressTest+0x43e [D:\Projects\20_Private_NScript\NativeAOTCrash20250814\HNSW.Demo\Program.cs @ 61]
HNSW_Demo!HNSW_Demo_HNSW_Demo_Program__CrashTest_0+0x174 [D:\Projects\20_Private_NScript\NativeAOTCrash20250814\HNSW.Demo\Program.cs @ 28]
HNSW_Demo!HNSW_Demo_HNSW_Demo_Program__Main+0x19 [D:\Projects\20_Private_NScript\NativeAOTCrash20250814\HNSW.Demo\Program.cs @ 10]
HNSW_Demo!HNSW_Demo__Module___StartupCodeMain+0xfc [<stdin> @ 15732480]
HNSW_Demo!wmain+0xb2 [D:\a\_work\1\s\src\coreclr\nativeaot\Bootstrap\main.cpp @ 226]
HNSW_Demo!invoke_main+0x22 [D:\a\_work\1\s\src\vctools\crt\vcstartup\src\startup\exe_common.inl @ 90]
HNSW_Demo!__scrt_common_main_seh+0x10c [D:\a\_work\1\s\src\vctools\crt\vcstartup\src\startup\exe_common.inl @ 288]
KERNEL32!BaseThreadInitThunk+0x17
ntdll!RtlUserThreadStart+0x2c
```

The source code of MemoryPackWriter<TBufferWriter>WritePackable<T>:

```
[StructLayout(LayoutKind.Auto)]
public ref struct MemoryPackWriter<TBufferWriter> where TBufferWriter : IBufferWriter<byte>
{
    ...
    
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WritePackable<T>(scoped in T? value)
        where T : IMemoryPackable<T>
    {
        depth++;
        if (depth == DepthLimit) MemoryPackSerializationException.ThrowReachedDepthLimit(typeof(T));
        T.Serialize(ref this, ref Unsafe.AsRef(in value));
        depth--;
    }

    ...
}

```