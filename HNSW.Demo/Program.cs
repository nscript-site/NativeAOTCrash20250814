using MemoryPack;

namespace HNSW.Demo;

internal class Program
{
    static void Main(string[] args)
    {
        CrashTest(args);
    }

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

    internal static void PressTest(int total = 1000000, int sliceMaxCount = 1000, bool enableItemSlices = true, bool enableNodeSlices = true)
    {
        Console.WriteLine($"[RUN PRESS TEST]: total - {total}, sliceMaxCount - {sliceMaxCount}, enableItemSlices - {enableItemSlices}, enableNodeSlices - {enableNodeSlices}");
        Console.WriteLine($"[{DateTime.Now.ToString()}] Generate data ...");
        HNSWIndex index = new HNSWIndex(HNSWPoint.CosineMetricUnitCompute);

        void Save(int num)
        {
            Console.WriteLine($"[{DateTime.Now.ToString()}] Serialize {num} items begin");
            var indexData = index.Serialize(sliceMaxCount, enableItemSlices, enableNodeSlices);
            Console.WriteLine($"[{DateTime.Now.ToString()}] Serialize {num} items to {indexData.TotalSize} bytes");
            Console.WriteLine($"[{DateTime.Now.ToString()}] Serialize {num} items finished");
        }

        for (int i = 0; i < total; i++)
        {
            index.MockAdd(new HNSWPoint { Label = $"test{i}", Data = new float[512] });
            const int saveBatch = 100000;
            if(i % saveBatch == 0)
            {
                Save(i);
            }
        }

        Save(total);
        Console.WriteLine($"[{DateTime.Now.ToString()}] Serialized all items finished");
    }

    static void Test(int total, int sliceMaxCount, bool nomalize = true)
    {
        Console.WriteLine($"[RUN TEST]: total - {total}, slice - {sliceMaxCount}, nomalize - {nomalize}");

        var vectors = HNSWPoint.Random(128, total, nomalize);
        var vectors2 = HNSWPoint.Random(128, 1, nomalize);

        Console.WriteLine($"{total} points generated");

        var index = new HNSWIndex(HNSWPoint.CosineMetricUnitCompute);

        index.BatchAdd(vectors, 100);

        Console.WriteLine($"index generated");

        var dataFile = $"GraphData_{total}_{sliceMaxCount}.bin";

        Console.WriteLine($"index deserialized");

        var data = index.Serialize(sliceMaxCount);

        Console.WriteLine($"index serialized");

        var originalResults = index.KnnQuery(vectors2[0], 5);
        Console.WriteLine("originalResults:");
        Console.WriteLine(index.Count);
        Console.WriteLine(originalResults[0].Distance);
        Console.WriteLine(originalResults[2].Distance);
        Console.WriteLine(originalResults[0].Point.Data[0]);
        Console.WriteLine(originalResults[0].Point.Label);

        var decodedIndex = HNSWIndex.Deserialize(HNSWPoint.CosineMetricUnitCompute, data);

        if (decodedIndex != null)
        {
            var decodeResults = decodedIndex.KnnQuery(vectors2[0], 5);
            Console.WriteLine("decodeResults:");
            Console.WriteLine(decodedIndex.Count);
            Console.WriteLine(decodeResults[0].Distance);
            Console.WriteLine(decodeResults[2].Distance);
            Console.WriteLine(decodeResults[0].Point.Data[0]);
            Console.WriteLine(decodeResults[0].Point.Label);
        }
    }
}
