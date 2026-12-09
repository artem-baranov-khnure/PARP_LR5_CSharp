using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;


namespace PARP_LR5_CSharp
{
    internal class Program
    {
        const int KEY_LEN = 15;
        const int BLOCK_SIZE = 200000;
        const int CHUNK = 1000;
        const int REPEAT_COUNT = 5;
        const string ALPHABET = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";

        static Random Rnd = new Random();
        static double SearchTime = 0;



        // "Параллелизм150903_u.pdf", p. 58
        static double GetMinTime(Action f, int Count = REPEAT_COUNT)
        {
            double Min = 1.0e9;
            for (int i = 0; i < Count; i++)
            {
                Stopwatch Watch = Stopwatch.StartNew();
                f();
                Watch.Stop();
                double Dif = Watch.Elapsed.TotalSeconds;
                if (Min > Dif)
                {
                    Min = Dif;
                }
            }
            return Min;
        }

        static bool CompareFiles(string Name1, string Name2)
        {
            byte[] Bytes1 = File.ReadAllBytes(Name1);
            byte[] Bytes2 = File.ReadAllBytes(Name2);
            if (Bytes1.Length != Bytes2.Length)
            {
                return false;
            }
            for (int i = 0; i < Bytes1.Length; i++)
            {
                if (Bytes1[i] != Bytes2[i])
                {
                    return false;
                }
            }
            return true;
        }



        // Task 1 -=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=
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

        // "Лр-5.pdf", p. 3-4
        static void WriteExampleFiles()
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
        }

        static void TestTask1(int n, int m)
        {
            if (File.Exists("keys.txt") && File.Exists("find.txt"))
            {
                Console.WriteLine("keys.txt, find.txt - existing files");
            }
            else
            {
                string[] Keys = null;
                double TimeKeys = GetMinTime(() => Keys = GenerateKeysFile("keys.txt", n), 1);
                double TimeFind = GetMinTime(() => GenerateSearchFile("find.txt", m, Keys), 1);

                Console.WriteLine("keys.txt:  " + Keys.Length + " keys,    time = " + (TimeKeys * 1000).ToString("F4") + " ms");
                Console.WriteLine("find.txt:  " + m + " keys,    time = " + (TimeFind * 1000).ToString("F4") + " ms");
            }

            WriteExampleFiles();
            Console.WriteLine("example_keys.txt, example_find.txt - data from the task");
        }



        // Task 2 -=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=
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

        static int SearchSequential(string[] Keys, string FindName, string OutName)
        {
            string[] Block = new string[BLOCK_SIZE];
            int[] Res = new int[BLOCK_SIZE];
            int Found = 0;
            SearchTime = 0;

            using (StreamReader Reader = new StreamReader(FindName, Encoding.ASCII))
            using (StreamWriter Writer = new StreamWriter(OutName, false, Encoding.ASCII))
            {
                int Count;
                while ((Count = ReadBlock(Reader, Block)) > 0)
                {
                    Stopwatch Watch = Stopwatch.StartNew();
                    for (int i = 0; i < Count; i++)
                    {
                        Res[i] = BinarySearch(Keys, Block[i]);
                        if (Res[i] >= 0)
                        {
                            Found++;
                        }
                    }
                    Watch.Stop();
                    SearchTime += Watch.Elapsed.TotalSeconds;

                    WriteBlock(Writer, Block, Res, Count);
                }
            }
            return Found;
        }

        static void TestTask2(string[] Keys, out double TimeSeq, out double TimeSeqSearch)
        {
            string[] ExampleKeys = LoadKeys("example_keys.txt");
            SearchSequential(ExampleKeys, "example_find.txt", "example_result.txt");

            Console.WriteLine("example_result.txt:");
            foreach (string Line in File.ReadAllLines("example_result.txt"))
            {
                Console.WriteLine("   " + Line);
            }

            int Found = 0;
            double MinSearch = 1.0e9;
            TimeSeq = GetMinTime(() =>
            {
                Found = SearchSequential(Keys, "find.txt", "result_seq.txt");
                if (MinSearch > SearchTime)
                {
                    MinSearch = SearchTime;
                }
            });
            TimeSeqSearch = MinSearch;

            Console.WriteLine("\nsequential:  found = " + Found
                + "   total = " + (TimeSeq * 1000).ToString("F4") + " ms"
                + "   search = " + (TimeSeqSearch * 1000).ToString("F4") + " ms");
        }



        // Task 3 -=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=
        static string[] SharedKeys;
        static string[] SharedBlock;
        static int[] SharedRes;
        static int SharedCount;
        static int NextIndex = 0;
        static int FoundCount = 0;
        static readonly object Locker = new object();

        // "Параллелизм150903_u.pdf", p. 150, 279
        // https://learn.microsoft.com/en-us/dotnet/api/system.threading.interlocked.add
        static void SearchThreadInterlocked()
        {
            int LocalFound = 0;
            while (true)
            {
                int Begin = Interlocked.Add(ref NextIndex, CHUNK) - CHUNK;
                if (Begin >= SharedCount)
                {
                    break;
                }
                int End = Math.Min(Begin + CHUNK, SharedCount);

                for (int i = Begin; i < End; i++)
                {
                    SharedRes[i] = BinarySearch(SharedKeys, SharedBlock[i]);
                    if (SharedRes[i] >= 0)
                    {
                        LocalFound++;
                    }
                }
            }
            Interlocked.Add(ref FoundCount, LocalFound);
        }

        // "Параллелизм150903_u.pdf", p. 150, 279, 291
        // https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/statements/lock
        static void SearchThreadLock()
        {
            while (true)
            {
                int Begin;
                lock (Locker)
                {
                    Begin = NextIndex;
                    NextIndex += CHUNK;
                }

                if (Begin >= SharedCount)
                {
                    break;
                }
                int End = Math.Min(Begin + CHUNK, SharedCount);

                int LocalFound = 0;
                for (int i = Begin; i < End; i++)
                {
                    SharedRes[i] = BinarySearch(SharedKeys, SharedBlock[i]);
                    if (SharedRes[i] >= 0)
                    {
                        LocalFound++;
                    }
                }

                lock (Locker)
                {
                    FoundCount += LocalFound;
                }
            }
        }

        // "Параллелизм150903_u.pdf", p. 151, 247-249
        // https://learn.microsoft.com/en-us/dotnet/api/system.threading.thread
        static int SearchThreads(string[] Keys, string FindName, string OutName, int Threads, ThreadStart ThreadFun)
        {
            SharedKeys = Keys;
            SharedBlock = new string[BLOCK_SIZE];
            SharedRes = new int[BLOCK_SIZE];
            FoundCount = 0;
            SearchTime = 0;
            Thread[] hThread = new Thread[Threads];

            using (StreamReader Reader = new StreamReader(FindName, Encoding.ASCII))
            using (StreamWriter Writer = new StreamWriter(OutName, false, Encoding.ASCII))
            {
                while ((SharedCount = ReadBlock(Reader, SharedBlock)) > 0)
                {
                    Stopwatch Watch = Stopwatch.StartNew();
                    NextIndex = 0;

                    for (int i = 0; i < Threads - 1; i++)
                    {
                        hThread[i] = new Thread(ThreadFun);
                        hThread[i].Start();
                    }
                    ThreadFun();
                    for (int i = 0; i < Threads - 1; i++)
                    {
                        hThread[i].Join();
                    }
                    Watch.Stop();
                    SearchTime += Watch.Elapsed.TotalSeconds;

                    WriteBlock(Writer, SharedBlock, SharedRes, SharedCount);
                }
            }
            return FoundCount;
        }

        // "Параллелизм150903_u.pdf", p. 46-47
        static void PrintParallel(string Name, int Threads, int Found, double Time, double TimeSearch,
            double TimeSeq, double TimeSeqSearch, bool Same)
        {

            double Sp = TimeSeq / Time;
            double SpSearch = TimeSeqSearch / TimeSearch;
            Console.WriteLine(Name + " p = " + Threads
                + "   found = " + Found
                + "   total = " + (Time * 1000).ToString("F4") + " ms"
                + "   search = " + (TimeSearch * 1000).ToString("F4") + " ms"
                + "   Sp = " + Sp.ToString("F4")
                + "   Sp(search) = " + SpSearch.ToString("F4")
                + "   Ep(search) = " + (SpSearch / Threads).ToString("F4")
                + "   " + (Same ? "OK" : "MISMATCH"));
        }

        static void TestTask3(string[] Keys, double TimeSeq, double TimeSeqSearch)
        {
            // https://learn.microsoft.com/en-us/dotnet/api/system.environment.processorcount
            int Cores = Environment.ProcessorCount;
            Console.WriteLine("number of processors: " + Cores + "\n");

            List<int> ThreadsList = new List<int>();
            for (int Threads = 1; Threads < Cores; Threads *= 2)
            {
                ThreadsList.Add(Threads);
            }
            ThreadsList.Add(Cores);

            string[] Names = { "Interlocked:     ", "lock:            " };
            ThreadStart[] Functions = { SearchThreadInterlocked, SearchThreadLock };

            for (int v = 0; v < 2; v++)
            {
                foreach (int Threads in ThreadsList)
                {
                    int Found = 0;
                    double TimeSearch = 1.0e9;
                    double Time = GetMinTime(() =>
                    {
                        Found = SearchThreads(Keys, "find.txt", "result_thr.txt", Threads, Functions[v]);
                        if (TimeSearch > SearchTime)
                        {
                            TimeSearch = SearchTime;
                        }
                    });
                    bool Same = CompareFiles("result_seq.txt", "result_thr.txt");
                    PrintParallel(Names[v], Threads, Found, Time, TimeSearch, TimeSeq, TimeSeqSearch, Same);
                }
                Console.WriteLine();
            }
        }



        static void Main(string[] args)
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            const string separator = "-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=";
            const int n = 1000000;
            const int m = 2000000;

            Console.WriteLine("Task 1 " + separator);
            TestTask1(n, m);

            string[] Keys = null;
            double TimeLoad = GetMinTime(() => Keys = LoadKeys("keys.txt"), 1);
            Console.WriteLine("load keys.txt: " + (TimeLoad * 1000).ToString("F4") + " ms");

            Console.WriteLine("\nTask 2 " + separator);
            TestTask2(Keys, out double TimeSeq, out double TimeSeqSearch);

            Console.WriteLine("\nTask 3 " + separator);
            TestTask3(Keys, TimeSeq, TimeSeqSearch);

            Console.ReadKey();
        }
    }
}