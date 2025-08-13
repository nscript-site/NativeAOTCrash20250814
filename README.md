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


```
0:000> !analyze -v 
Reloading current modules
.....................
*** WARNING: Unable to verify checksum for HNSW.Demo.exe
*******************************************************************************
*                                                                             *
*                        Exception Analysis                                   *
*                                                                             *
*******************************************************************************


KEY_VALUES_STRING: 1

    Key  : AV.Type
    Value: Execute

    Key  : Analysis.CPU.mSec
    Value: 1906

    Key  : Analysis.Elapsed.mSec
    Value: 40767

    Key  : Analysis.IO.Other.Mb
    Value: 0

    Key  : Analysis.IO.Read.Mb
    Value: 23

    Key  : Analysis.IO.Write.Mb
    Value: 59

    Key  : Analysis.Init.CPU.mSec
    Value: 2015

    Key  : Analysis.Init.Elapsed.mSec
    Value: 1668442

    Key  : Analysis.Memory.CommitPeak.Mb
    Value: 127

    Key  : Analysis.Version.DbgEng
    Value: 10.0.27871.1001

    Key  : Analysis.Version.Description
    Value: 10.2505.01.02 amd64fre

    Key  : Analysis.Version.Ext
    Value: 1.2505.1.2

    Key  : Failure.Bucket
    Value: SOFTWARE_NX_FAULT_NULL_INVALID_POINTER_EXECUTE_c0000005_HNSW.Demo.exe!MemoryPack_Core_MemoryPack_MemoryPackWriter_1_System___Canon___WritePackable_System___Canon_

    Key  : Failure.Exception.Code
    Value: 0xc0000005

    Key  : Failure.Hash
    Value: {7a66937c-972b-8865-a4cb-ec8989fb92aa}

    Key  : Failure.ProblemClass.Primary
    Value: SOFTWARE_NX_FAULT

    Key  : Faulting.IP.Type
    Value: Null

    Key  : Timeline.OS.Boot.DeltaSec
    Value: 23967

    Key  : Timeline.Process.Start.DeltaSec
    Value: 1668

    Key  : WER.OS.Branch
    Value: ge_release

    Key  : WER.OS.Version
    Value: 10.0.26100.1

    Key  : WER.Process.Version
    Value: 1.0.0.0


NTGLOBALFLAG:  70

APPLICATION_VERIFIER_FLAGS:  0

EXCEPTION_RECORD:  (.exr -1)
ExceptionAddress: 0000000000000000
   ExceptionCode: c0000005 (Access violation)
  ExceptionFlags: 00000000
NumberParameters: 2
   Parameter[0]: 0000000000000008
   Parameter[1]: 0000000000000000
Attempt to execute non-executable address 0000000000000000

FAULTING_THREAD:  3590

PROCESS_NAME:  HNSW.Demo.exe

EXECUTE_ADDRESS: 0

ERROR_CODE: (NTSTATUS) 0xc0000005 - 0x%p            0x%p                    %s

EXCEPTION_CODE_STR:  c0000005

EXCEPTION_PARAMETER1:  0000000000000008

EXCEPTION_PARAMETER2:  0000000000000000

STACK_TEXT:  
0000008d`7a78f668 00007ff6`61b5eade     : 0000008d`7a78f698 0000026a`4fa1b1e8 0000008d`7a78f858 00000000`000003e8 : 0x0
0000008d`7a78f670 00007ff6`61b5ee85     : 00007ff6`61d55cf8 00000000`00000000 0000026a`53dabed8 00007ff6`61a5e608 : HNSW_Demo!MemoryPack_Core_MemoryPack_MemoryPackWriter_1<System___Canon>__WritePackable<System___Canon>+0x2e
0000008d`7a78f6b0 00007ff6`61b52e75     : 00000000`00000000 00000000`00000000 00000000`00000000 00007ff6`61a5e571 : HNSW_Demo!MemoryPack_Core_MemoryPack_MemoryPackWriter_1<System___Canon>__WritePackableSpan<System___Canon>+0x85
0000008d`7a78f710 00007ff6`61b5eb63     : 0000008d`7a78f8c8 00007ff6`61b56392 00000000`00000200 00000000`00000200 : HNSW_Demo!HNSW_HNSW_ItemSlice__MemoryPack_IMemoryPackable_HNSW_ItemSlice__Serialize<System___Canon>+0x105
0000008d`7a78f770 00007ff6`61b560e2     : 0000026a`57798f60 0000008d`7a78f8c0 00007ff6`61d3dd50 0000026a`576fb048 : HNSW_Demo!MemoryPack_Core_MemoryPack_MemoryPackWriter_1<System___Canon>__WriteValue<System___Canon>+0x53
0000008d`7a78f7c0 00007ff6`619e8c3e     : 0000026a`53c05738 0000026a`576faf00 0000026a`53c04d3e 00007ff6`61a938f3 : HNSW_Demo!MemoryPack_Core_MemoryPack_MemoryPackSerializer__Serialize_2<System___Canon>+0x342
0000008d`7a78f920 00007ff6`619ed64b     : 88dddafb`53268d62 0000026a`576fa788 0000026a`576f9d28 00007ff6`619e8323 : HNSW_Demo!HNSW_HNSW_HNSWIndex__Serialize_1+0x1de
0000008d`7a78f9c0 00007ff6`619ed3fe     : 88dddafb`531c1dff 00007ff6`61a938f3 0000026a`53c04cf8 00007ff6`619f3eba : HNSW_Demo!HNSW_Demo_HNSW_Demo_Program___PressTest_g__Save_4_0+0x1eb
0000008d`7a78fa30 00007ff6`619ecfa4     : 00000000`00000001 00007ff6`61a868e2 00000000`00000000 0000026a`53c049a0 : HNSW_Demo!HNSW_Demo_HNSW_Demo_Program__PressTest+0x43e
0000008d`7a78fac0 00007ff6`619ece29     : 00000000`00000001 00000000`00000000 00000000`00000000 0000026a`53c04688 : HNSW_Demo!HNSW_Demo_HNSW_Demo_Program__CrashTest_0+0x174
0000008d`7a78fb30 00007ff6`61b21fec     : 0000026a`53c04a48 00007ff6`61b6fb91 ffffffff`ffffffff 0000026a`4f937920 : HNSW_Demo!HNSW_Demo_HNSW_Demo_Program__Main+0x19
0000008d`7a78fb60 00007ff6`61b64c32     : 0000026a`4f941780 00007ff6`61cad790 00007ff6`619e0000 00000000`00000001 : HNSW_Demo!HNSW_Demo__Module___StartupCodeMain+0xfc
0000008d`7a78fbb0 00007ff6`61bcf720     : 0000026a`4f941780 00000000`00000000 00000000`00000000 00000000`00000000 : HNSW_Demo!wmain+0xb2
(Inline Function) --------`--------     : --------`-------- --------`-------- --------`-------- --------`-------- : HNSW_Demo!invoke_main+0x22
0000008d`7a78fc00 00007ffb`390be8d7     : 00000000`00000000 00000000`00000000 00000000`00000000 00000000`00000000 : HNSW_Demo!__scrt_common_main_seh+0x10c
0000008d`7a78fc40 00007ffb`3a3fc34c     : 00000000`00000000 00000000`00000000 00000000`00000001 0000008d`7ab7f000 : KERNEL32!BaseThreadInitThunk+0x17
0000008d`7a78fc70 00000000`00000000     : 00000000`00000000 00000000`00000000 00000000`00000000 00000000`00000000 : ntdll!RtlUserThreadStart+0x2c


STACK_COMMAND: ~0s; .ecxr ; kb

SYMBOL_NAME:  HNSW_Demo!MemoryPack_Core_MemoryPack_MemoryPackWriter_1<System___Canon>__WritePackable<System___Canon>+2e

MODULE_NAME: HNSW_Demo

IMAGE_NAME:  HNSW.Demo.exe

FAILURE_BUCKET_ID:  SOFTWARE_NX_FAULT_NULL_INVALID_POINTER_EXECUTE_c0000005_HNSW.Demo.exe!MemoryPack_Core_MemoryPack_MemoryPackWriter_1_System___Canon___WritePackable_System___Canon_

OS_VERSION:  10.0.26100.1

BUILDLAB_STR:  ge_release

OSPLATFORM_TYPE:  x64

OSNAME:  Windows 10

IMAGE_VERSION:  1.0.0.0

FAILURE_ID_HASH:  {7a66937c-972b-8865-a4cb-ec8989fb92aa}

Followup:     MachineOwner
---------

0:000> .exr -1
ExceptionAddress: 0000000000000000
   ExceptionCode: c0000005 (Access violation)
  ExceptionFlags: 00000000
NumberParameters: 2
   Parameter[0]: 0000000000000008
   Parameter[1]: 0000000000000000
Attempt to execute non-executable address 0000000000000000

0:000> ~0s; .ecxr ; kb
00000000`00000000 ??              ???
Unable to get exception context, HRESULT 0x8000FFFF
 # RetAddr               : Args to Child                                                           : Call Site
00 00007ff6`61b5eade     : 0000008d`7a78f698 0000026a`4fa1b1e8 0000008d`7a78f858 00000000`000003e8 : 0x0
01 00007ff6`61b5ee85     : 00007ff6`61d55cf8 00000000`00000000 0000026a`53dabed8 00007ff6`61a5e608 : HNSW_Demo!MemoryPack_Core_MemoryPack_MemoryPackWriter_1<System___Canon>__WritePackable<System___Canon>+0x2e
02 00007ff6`61b52e75     : 00000000`00000000 00000000`00000000 00000000`00000000 00007ff6`61a5e571 : HNSW_Demo!MemoryPack_Core_MemoryPack_MemoryPackWriter_1<System___Canon>__WritePackableSpan<System___Canon>+0x85
03 00007ff6`61b5eb63     : 0000008d`7a78f8c8 00007ff6`61b56392 00000000`00000200 00000000`00000200 : HNSW_Demo!HNSW_HNSW_ItemSlice__MemoryPack_IMemoryPackable_HNSW_ItemSlice__Serialize<System___Canon>+0x105 [D:\Projects\20_Private_NScript\NativeAOTCrash20250814\HNSW\obj\Release\net9.0\MemoryPack.Generator\MemoryPack.Generator.MemoryPackGenerator\HNSW.ItemSlice.MemoryPackFormatter.g.cs @ 71] 
04 00007ff6`61b560e2     : 0000026a`57798f60 0000008d`7a78f8c0 00007ff6`61d3dd50 0000026a`576fb048 : HNSW_Demo!MemoryPack_Core_MemoryPack_MemoryPackWriter_1<System___Canon>__WriteValue<System___Canon>+0x53
05 00007ff6`619e8c3e     : 0000026a`53c05738 0000026a`576faf00 0000026a`53c04d3e 00007ff6`61a938f3 : HNSW_Demo!MemoryPack_Core_MemoryPack_MemoryPackSerializer__Serialize_2<System___Canon>+0x342
06 00007ff6`619ed64b     : 88dddafb`53268d62 0000026a`576fa788 0000026a`576f9d28 00007ff6`619e8323 : HNSW_Demo!HNSW_HNSW_HNSWIndex__Serialize_1+0x1de [D:\Projects\20_Private_NScript\NativeAOTCrash20250814\HNSW\HNSWIndex.cs @ 290] 
07 00007ff6`619ed3fe     : 88dddafb`531c1dff 00007ff6`61a938f3 0000026a`53c04cf8 00007ff6`619f3eba : HNSW_Demo!HNSW_Demo_HNSW_Demo_Program___PressTest_g__Save_4_0+0x1eb [D:\Projects\20_Private_NScript\NativeAOTCrash20250814\HNSW.Demo\Program.cs @ 45] 
08 00007ff6`619ecfa4     : 00000000`00000001 00007ff6`61a868e2 00000000`00000000 0000026a`53c049a0 : HNSW_Demo!HNSW_Demo_HNSW_Demo_Program__PressTest+0x43e [D:\Projects\20_Private_NScript\NativeAOTCrash20250814\HNSW.Demo\Program.cs @ 61] 
09 00007ff6`619ece29     : 00000000`00000001 00000000`00000000 00000000`00000000 0000026a`53c04688 : HNSW_Demo!HNSW_Demo_HNSW_Demo_Program__CrashTest_0+0x174 [D:\Projects\20_Private_NScript\NativeAOTCrash20250814\HNSW.Demo\Program.cs @ 28] 
0a 00007ff6`61b21fec     : 0000026a`53c04a48 00007ff6`61b6fb91 ffffffff`ffffffff 0000026a`4f937920 : HNSW_Demo!HNSW_Demo_HNSW_Demo_Program__Main+0x19 [D:\Projects\20_Private_NScript\NativeAOTCrash20250814\HNSW.Demo\Program.cs @ 10] 
0b 00007ff6`61b64c32     : 0000026a`4f941780 00007ff6`61cad790 00007ff6`619e0000 00000000`00000001 : HNSW_Demo!HNSW_Demo__Module___StartupCodeMain+0xfc
0c 00007ff6`61bcf720     : 0000026a`4f941780 00000000`00000000 00000000`00000000 00000000`00000000 : HNSW_Demo!wmain+0xb2 [D:\a\_work\1\s\src\coreclr\nativeaot\Bootstrap\main.cpp @ 226] 
0d (Inline Function)     : --------`-------- --------`-------- --------`-------- --------`-------- : HNSW_Demo!invoke_main+0x22 [D:\a\_work\1\s\src\vctools\crt\vcstartup\src\startup\exe_common.inl @ 90] 
0e 00007ffb`390be8d7     : 00000000`00000000 00000000`00000000 00000000`00000000 00000000`00000000 : HNSW_Demo!__scrt_common_main_seh+0x10c [D:\a\_work\1\s\src\vctools\crt\vcstartup\src\startup\exe_common.inl @ 288] 
0f 00007ffb`3a3fc34c     : 00000000`00000000 00000000`00000000 00000000`00000001 0000008d`7ab7f000 : KERNEL32!BaseThreadInitThunk+0x17
10 00000000`00000000     : 00000000`00000000 00000000`00000000 00000000`00000000 00000000`00000000 : ntdll!RtlUserThreadStart+0x2c
```

Additionally, I set the TargetFramework to net10.0 and compiled with 10.0.100-preview.7.25380.108. As a result, both crashed:

```
PS D:\test\NativeAOTCrash20250814\dist\publish-aot-demo> .\HNSW.Demo.exe
[RUN CRASH TEST]: useAotStub - False
[RUN PRESS TEST]: total - 10000, sliceMaxCount - 20000, enableItemSlices - True, enableNodeSlices - True
[2025/8/14 7:27:58] Generate data ...
[2025/8/14 7:27:58] Serialize 0 items begin
[2025/8/14 7:27:58] Serialize 0 items to 2426 bytes
[2025/8/14 7:27:58] Serialize 0 items finished
[2025/8/14 7:27:58] Serialize 10000 items begin
[2025/8/14 7:27:58] Serialize 10000 items to 23778941 bytes
[2025/8/14 7:27:58] Serialize 10000 items finished
[2025/8/14 7:27:58] Serialized all items finished
[RUN PRESS TEST]: total - 10000, sliceMaxCount - 1000, enableItemSlices - False, enableNodeSlices - True
[2025/8/14 7:27:58] Generate data ...
[2025/8/14 7:27:58] Serialize 0 items begin
[2025/8/14 7:27:58] Serialize 0 items to 2426 bytes
[2025/8/14 7:27:58] Serialize 0 items finished
[2025/8/14 7:27:58] Serialize 10000 items begin
[2025/8/14 7:27:58] Serialize 10000 items to 3050101 bytes
[2025/8/14 7:27:58] Serialize 10000 items finished
[2025/8/14 7:27:58] Serialized all items finished
[RUN PRESS TEST]: total - 10000, sliceMaxCount - 1000, enableItemSlices - True, enableNodeSlices - False
[2025/8/14 7:27:58] Generate data ...
[2025/8/14 7:27:58] Serialize 0 items begin
[2025/8/14 7:27:58] Serialize 0 items to 2426 bytes
[2025/8/14 7:27:58] Serialize 0 items finished
[2025/8/14 7:27:58] Serialize 10000 items begin
Unhandled exception. System.ArgumentException: An item with the same key has already been added.
   at Internal.Runtime.TypeLoader.TypeLoaderEnvironment.RegisterDynamicGenericTypesAndMethods(TypeLoaderEnvironment.DynamicGenericsRegistrationData) + 0x385
   at Internal.Runtime.TypeLoader.TypeBuilder.RegisterGenericTypesAndMethods() + 0x150
   at Internal.Runtime.TypeLoader.TypeBuilder.FinishTypeAndMethodBuilding() + 0x381
   at Internal.Runtime.TypeLoader.TypeBuilder.TryBuildGenericMethod(InstantiatedMethod, IntPtr&) + 0x35
   at Internal.Runtime.TypeLoader.TypeLoaderEnvironment.TryGetGenericVirtualMethodPointer(InstantiatedMethod, IntPtr&, IntPtr&) + 0x24d
   at Internal.Runtime.TypeLoader.TypeLoaderEnvironment.ResolveGenericVirtualMethodTarget(RuntimeTypeHandle, RuntimeMethodHandle) + 0xae
   at System.Runtime.TypeLoaderExports.CacheMiss(IntPtr, IntPtr, RuntimeObjectFactory, Object) + 0x3c
   at System.Runtime.TypeLoaderExports.GVMLookupForSlotSlow(Object, RuntimeMethodHandle) + 0x68
   at MemoryPack.MemoryPackSerializer.Serialize[T](T&, MemoryPackSerializerOptions) + 0x1c4
   at HNSW.HNSWIndex.Serialize(Int32 sliceMaxCount, Boolean enableItemSlices, Boolean enableNodeSlices) + 0x11f
   at HNSW.Demo.Program.<PressTest>g__Save|4_0(Int32, Program.<>c__DisplayClass4_0&) + 0x24d
   at HNSW.Demo.Program.PressTest(Int32, Int32, Boolean, Boolean) + 0x458
   at HNSW.Demo.Program.CrashTest(Boolean) + 0x186
   at HNSW.Demo.Program.Main(String[] args) + 0x19
PS D:\test\NativeAOTCrash20250814\dist\publish-aot-demo> .\HNSW.Demo.exe 1
[RUN CRASH TEST]: useAotStub - True
[RUN PRESS TEST]: total - 10000, sliceMaxCount - 20000, enableItemSlices - True, enableNodeSlices - True
[2025/8/14 7:28:21] Generate data ...
[2025/8/14 7:28:21] Serialize 0 items begin
```