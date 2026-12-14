using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;


namespace PARP_LR5_CSharp
{
    internal class Program
    {
        const int KEY_LEN = 15;
        const int BLOCK_SIZE = 200000;  // keys of find.txt in memory at the same time
        const int CHUNK = 1000;         // keys that a thread takes at once
        const int REPEAT_COUNT = 5;
        const int KEYS_COUNT = 500000;
        const int FIND_COUNT = 500000;
        const string ALPHABET = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";

        static readonly Random Rnd = new Random();



        // File generation -=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-
        static string RandomKey()
        {
            char[] Key = new char[KEY_LEN];
            for (int i = 0; i < KEY_LEN; i++)
            {
                Key[i] = ALPHABET[Rnd.Next(ALPHABET.Length)];
            }
            return new string(Key);
        }

        static string[] GenerateKeysFile(string Name, int n)
        {
            SortedSet<string> Set = new SortedSet<string>(StringComparer.Ordinal);
            while (Set.Count < n)
            {
                Set.Add(RandomKey());
            }
            string[] Keys = new string[Set.Count];
            Set.CopyTo(Keys);

            using (StreamWriter Writer = new StreamWriter(Name, false, Encoding.ASCII))
            {
                Writer.Write(Keys.Length + "\n");
                foreach (string Key in Keys)
                {
                    Writer.Write(Key + "\n");
                }
            }

            return Keys;
        }

        static void GenerateSearchFile(string Name, int m, string[] Keys)
        {
            using (StreamWriter Writer = new StreamWriter(Name, false, Encoding.ASCII))
            {
                for (int i = 0; i < m; i++)
                {
                    if (Rnd.Next(2) == 0)
                    {
                        Writer.Write(Keys[Rnd.Next(Keys.Length)] + "\n");
                    }
                    else
                    {
                        Writer.Write(RandomKey() + "\n");
                    }
                }
            }
        }

        static void PrepareFiles()
        {
            if (File.Exists("keys.txt") && File.Exists("find.txt")
                && File.ReadLines("keys.txt").First() == KEYS_COUNT.ToString())
            {
                Console.WriteLine("\nkeys.txt, find.txt - existing files");
                return;
            }

            string[] Keys = GenerateKeysFile("keys.txt", KEYS_COUNT);
            GenerateSearchFile("find.txt", FIND_COUNT, Keys);
            Console.WriteLine("\nkeys.txt, find.txt - new files");
        }



        // Sequential search -=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-
        static string[] LoadKeys(string Name)
        {
            using (StreamReader Reader = new StreamReader(Name, Encoding.ASCII))
            {
                int n = int.Parse(Reader.ReadLine());
                string[] Keys = new string[n];
                for (int i = 0; i < n; i++)
                {
                    Keys[i] = Reader.ReadLine();
                }
                return Keys;
            }
        }

        static int ReadBlock(StreamReader Reader, string[] Block)
        {
            int Count = 0;
            string Line;
            while (Count < BLOCK_SIZE && (Line = Reader.ReadLine()) != null)
            {
                if (Line.Length == 0)
                {
                    continue;
                }
                Block[Count] = Line;
                Count++;
            }
            return Count;
        }

        // "Лр-5.pdf", p. 3
        static void WriteBlock(StreamWriter Writer, string[] Block, int[] Res, int Count)
        {
            for (int i = 0; i < Count; i++)
            {
                if (Res[i] >= 0)
                {
                    Writer.Write(Block[i] + " is found at index " + Res[i] + "\n");
                }
                else
                {
                    Writer.Write(Block[i] + " is NOT FOUND\n");
                }
            }
        }

        // https://en.wikipedia.org/wiki/Binary_search
        // https://learn.microsoft.com/en-us/dotnet/api/system.string.compareordinal
        static int BinarySearch(string[] Keys, string Key)
        {
            int Left = 0;
            int Right = Keys.Length - 1;
            while (Left <= Right)
            {
                int Mid = (Left + Right) / 2;
                int Cmp = string.CompareOrdinal(Keys[Mid], Key);
                if (Cmp == 0)
                {
                    return Mid;
                }
                if (Cmp < 0)
                {
                    Left = Mid + 1;
                }
                else
                {
                    Right = Mid - 1;
                }
            }
            return -1;
        }

        // One block of find.txt: the index of Block[i] in Keys (or -1) is written to Res[i]
        class SearchData
        {
            public string[] Keys;
            public string[] Block;
            public int[] Res;
            public int Count;
        }

        static int SearchRange(SearchData Data, int Begin, int End)
        {
            int Found = 0;
            for (int i = Begin; i < End; i++)
            {
                Data.Res[i] = BinarySearch(Data.Keys, Data.Block[i]);
                if (Data.Res[i] >= 0)
                {
                    Found++;
                }
            }
            return Found;
        }

        static int SearchChunk(SearchData Data, int Begin)
        {
            return SearchRange(Data, Begin, Math.Min(Begin + CHUNK, Data.Count));
        }

        delegate int SearchFunction(SearchData Data, int Threads);

        static int SearchSequential(SearchData Data, int Threads)
        {
            return SearchRange(Data, 0, Data.Count);
        }



        // Threads -=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-
        static int NextIndex = 0;
        static int FoundCount = 0;
        static readonly object Locker = new object();

        // "Параллелизм150903_u.pdf", p. 150, 279
        // https://learn.microsoft.com/en-us/dotnet/api/system.threading.interlocked.add
        static void ThreadInterlocked(SearchData Data)
        {
            int LocalFound = 0;
            while (true)
            {
                int Begin = Interlocked.Add(ref NextIndex, CHUNK) - CHUNK;
                if (Begin >= Data.Count)
                {
                    break;
                }
                LocalFound += SearchChunk(Data, Begin);
            }
            Interlocked.Add(ref FoundCount, LocalFound);
        }

        // "Параллелизм150903_u.pdf", p. 150, 279, 291
        // https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/statements/lock
        static void ThreadLock(SearchData Data)
        {
            int LocalFound = 0;
            while (true)
            {
                int Begin;
                lock (Locker)
                {
                    Begin = NextIndex;
                    NextIndex += CHUNK;
                }

                if (Begin >= Data.Count)
                {
                    break;
                }
                LocalFound += SearchChunk(Data, Begin);
            }

            lock (Locker)
            {
                FoundCount += LocalFound;
            }
        }

        // "Параллелизм150903_u.pdf", p. 151, 247-249
        // https://learn.microsoft.com/en-us/dotnet/api/system.threading.thread
        static int RunThreads(SearchData Data, int Threads, Action<SearchData> ThreadFun)
        {
            Thread[] hThread = new Thread[Threads - 1];
            NextIndex = 0;
            FoundCount = 0;

            for (int i = 0; i < hThread.Length; i++)
            {
                hThread[i] = new Thread(() => ThreadFun(Data));
                hThread[i].Start();
            }
            ThreadFun(Data);

            foreach (Thread Thread in hThread)
            {
                Thread.Join();
            }
            return FoundCount;
        }

        static int SearchInterlocked(SearchData Data, int Threads)
        {
            return RunThreads(Data, Threads, ThreadInterlocked);
        }

        static int SearchLock(SearchData Data, int Threads)
        {
            return RunThreads(Data, Threads, ThreadLock);
        }



        // TPL -=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-
        // https://learn.microsoft.com/en-us/dotnet/standard/parallel-programming/how-to-write-a-parallel-for-loop-with-thread-local-variables
        static int SearchParallelFor(SearchData Data, int Threads)
        {
            int Found = 0;
            int Chunks = (Data.Count + CHUNK - 1) / CHUNK;
            ParallelOptions Options = new ParallelOptions { MaxDegreeOfParallelism = Threads };

            Parallel.For(0, Chunks, Options,
                () => 0,
                (Chunk, State, LocalFound) => LocalFound + SearchChunk(Data, Chunk * CHUNK),
                LocalFound => Interlocked.Add(ref Found, LocalFound));

            return Found;
        }

        // https://learn.microsoft.com/en-us/dotnet/standard/parallel-programming/task-based-asynchronous-programming
        static int SearchTasks(SearchData Data, int Threads)
        {
            int Next = 0;
            Task<int>[] Tasks = new Task<int>[Threads];

            for (int i = 0; i < Threads; i++)
            {
                Tasks[i] = Task.Run(() =>
                {
                    int LocalFound = 0;
                    while (true)
                    {
                        int Begin = Interlocked.Add(ref Next, CHUNK) - CHUNK;
                        if (Begin >= Data.Count)
                        {
                            return LocalFound;
                        }
                        LocalFound += SearchChunk(Data, Begin);
                    }
                });
            }
            Task.WaitAll(Tasks);

            return Tasks.Sum(Task => Task.Result);
        }



        // Measurements -=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=
        static readonly (string Name, SearchFunction Search)[] PARALLEL = {
            ("Thread Interlocked", SearchInterlocked),
            ("Thread lock", SearchLock),
            ("TPL Parallel.For", SearchParallelFor),
            ("TPL Task", SearchTasks) };

        struct Measurement
        {
            public int Threads;
            public int Count;
            public int Found;
            public double Total;   // read + search + write, ms
            public double Search;  // search only, ms
        }

        static Measurement SearchFile(string[] Keys, string FindName, string OutName, SearchFunction Search, int Threads)
        {
            Measurement Result = new Measurement { Threads = Threads };
            Stopwatch TotalWatch = Stopwatch.StartNew();
            Stopwatch SearchWatch = new Stopwatch();
            SearchData Data = new SearchData { Keys = Keys, Block = new string[BLOCK_SIZE], Res = new int[BLOCK_SIZE] };

            using (StreamReader Reader = new StreamReader(FindName, Encoding.ASCII))
            using (StreamWriter Writer = new StreamWriter(OutName, false, Encoding.ASCII))
            {
                while ((Data.Count = ReadBlock(Reader, Data.Block)) > 0)
                {
                    SearchWatch.Start();
                    Result.Found += Search(Data, Threads);
                    SearchWatch.Stop();

                    Result.Count += Data.Count;
                    WriteBlock(Writer, Data.Block, Data.Res, Data.Count);
                }
            }

            Result.Total = TotalWatch.Elapsed.TotalMilliseconds;
            Result.Search = SearchWatch.Elapsed.TotalMilliseconds;
            return Result;
        }

        // "Параллелизм150903_u.pdf", p. 58
        static Measurement Measure(string[] Keys, string OutName, SearchFunction Search, int Threads)
        {
            Measurement Best = SearchFile(Keys, "find.txt", OutName, Search, Threads);
            for (int i = 1; i < REPEAT_COUNT; i++)
            {
                Measurement Current = SearchFile(Keys, "find.txt", OutName, Search, Threads);
                Best.Total = Math.Min(Best.Total, Current.Total);
                Best.Search = Math.Min(Best.Search, Current.Search);
            }
            return Best;
        }

        static bool CompareFiles(string Name1, string Name2)
        {
            return File.ReadAllBytes(Name1).AsSpan().SequenceEqual(File.ReadAllBytes(Name2));
        }



        // Output -=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=
        static void PrintTitle(string Title)
        {
            Console.WriteLine("\n\n=== " + Title + " " + new string('=', 90 - Title.Length) + "\n");
        }

        static void PrintHeader()
        {
            string Columns = $"{"Time, ms",9}{"Speedup",9}{"Efficiency",12}{"Cost, ms",10}";

            Console.WriteLine("Logical processors: " + Environment.ProcessorCount + "\n");
            Console.WriteLine($"{"",-18}|{"",8} |{"     Total (read + search + write)",-40} |{"              Search only",-40} |");
            Console.WriteLine($"{"Version",-18}|{"Threads",8} |{Columns} |{Columns} | Check");
            Console.WriteLine(new string('-', 119));
        }

        // "Параллелизм150903_u.pdf", p. 46-47
        static string FormatIndicators(double SeqTime, double Time, int Threads)
        {
            double Speedup = SeqTime / Time;
            double Efficiency = Speedup / Threads;
            double Cost = Threads * Time;

            return $"{Time,9:F1}{Speedup,8:F2}x{Efficiency * 100,11:F1}%{Cost,10:F1}";
        }

        static void PrintRow(string Name, Measurement Seq, Measurement M, bool Same)
        {
            Console.WriteLine($"{Name,-18}|{M.Threads,8} |"
                + FormatIndicators(Seq.Total, M.Total, M.Threads) + " |"
                + FormatIndicators(Seq.Search, M.Search, M.Threads) + " | "
                + (Same ? "OK" : "MISMATCH"));
        }



        // Tests -=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=
        // "Лр-5.pdf", p. 3-4
        static void TestExample()
        {
            string[] Keys = {
                "123456789012345", "AABBCCDDEEFFGGH", "MMNNNNNNNNNNNNN", "MMNNNNNNNNNNNNO",
                "NNNNNNNNNN12345", "NNNNNNNNNN12346", "This is a key22", "aabbCCDDEEFFGGh",
                "mMNNNNNNNNNNNNN", "not the lastkey" };
            string[] Find = {
                "MMNNNNNNNNNNNNN", "NOT the lastkey", "mMNNNNNNNNNNNNN",
                "AABBCCDDEEFFGGH", "AABBCCDDEEFFGG0" };

            File.WriteAllText("example_keys.txt", "10\n" + string.Join("\n", Keys) + "\n", Encoding.ASCII);
            File.WriteAllText("example_find.txt", string.Join("\n", Find) + "\n", Encoding.ASCII);

            SearchFile(LoadKeys("example_keys.txt"), "example_find.txt", "example_result.txt", SearchSequential, 1);

            PrintTitle("Example from the task (example_result.txt)");
            Console.Write(File.ReadAllText("example_result.txt"));
        }

        static void TestVersions()
        {
            PrepareFiles();
            string[] Keys = LoadKeys("keys.txt");
            Measurement Seq = Measure(Keys, "result_seq.txt", SearchSequential, 1);

            double FindMb = new FileInfo("find.txt").Length / (1024.0 * 1024.0);
            PrintTitle($"{Keys.Length} keys in keys.txt, {Seq.Count} keys in find.txt ({FindMb:F1} MB), {Seq.Found} found");
            PrintHeader();
            PrintRow("Sequential", Seq, Seq, true);

            foreach ((string Name, SearchFunction Search) in PARALLEL)
            {
                // https://learn.microsoft.com/en-us/dotnet/api/system.environment.processorcount
                Measurement M = Measure(Keys, "result_par.txt", Search, Environment.ProcessorCount);
                bool Same = M.Found == Seq.Found && CompareFiles("result_seq.txt", "result_par.txt");
                PrintRow(Name, Seq, M, Same);
            }
        }

        static void Main(string[] args)
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

            TestExample();
            TestVersions();

            Console.WriteLine("\nPress any key to continue . . .");
            Console.ReadKey();
        }
    }
}
