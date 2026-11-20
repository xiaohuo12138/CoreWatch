using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace DesktopMonitor
{
    /// <summary>保存一次采样；速率单位为字节/秒，容量单位为字节。</summary>
    public sealed class ResourceSample
    {
        public double CpuPercent;
        public ulong MemoryUsed;
        public ulong MemoryTotal;
        public double? DiskRead;
        public double? DiskWrite;
        public double NetworkReceive;
        public double NetworkSend;
        public double? GpuPercent;
    }

    /// <summary>常驻计数器查询，避免每次刷新创建进程或执行 WMI 查询。</summary>
    public sealed class ResourceSampler : IDisposable
    {
        private readonly PdhQuery counters = new PdhQuery();
        private readonly Stopwatch elapsed = Stopwatch.StartNew();
        private readonly Dictionary<string, long[]> networkBaseline = new Dictionary<string, long[]>();
        private ulong previousIdle;
        private ulong previousTotal;
        private double previousSeconds;

        public ResourceSampler()
        {
            counters.Add("read", @"\PhysicalDisk(_Total)\Disk Read Bytes/sec");
            counters.Add("write", @"\PhysicalDisk(_Total)\Disk Write Bytes/sec");
            counters.Add("gpu", @"\GPU Engine(*)\Utilization Percentage");
            Sample();
        }

        /// <summary>利用相邻采样差值计算 CPU 和网速；首次读数仅用于建立基线。</summary>
        public ResourceSample Sample()
        {
            ResourceSample sample = new ResourceSample();
            NativeMethods.CpuTime idle;
            NativeMethods.CpuTime kernel;
            NativeMethods.CpuTime user;
            if (!NativeMethods.GetSystemTimes(out idle, out kernel, out user))
            {
                throw new InvalidOperationException("无法读取 CPU 时间。");
            }
            ulong total = kernel.Value + user.Value;
            ulong totalDelta = total - previousTotal;
            ulong idleDelta = idle.Value - previousIdle;
            if (previousTotal != 0 && totalDelta > 0)
            {
                sample.CpuPercent = Math.Max(0, Math.Min(100, 100.0 * (totalDelta - Math.Min(totalDelta, idleDelta)) / totalDelta));
            }
            previousTotal = total;
            previousIdle = idle.Value;

            NativeMethods.MemoryStatus memory = new NativeMethods.MemoryStatus();
            memory.Length = (uint)Marshal.SizeOf(typeof(NativeMethods.MemoryStatus));
            if (!NativeMethods.GlobalMemoryStatusEx(ref memory))
            {
                throw new InvalidOperationException("无法读取物理内存。");
            }
            sample.MemoryTotal = memory.TotalPhysical;
            sample.MemoryUsed = memory.TotalPhysical - memory.AvailablePhysical;

            double seconds = elapsed.Elapsed.TotalSeconds;
            double interval = seconds - previousSeconds;
            HashSet<string> currentAdapters = new HashSet<string>();
            foreach (NetworkInterface adapter in NetworkInterface.GetAllNetworkInterfaces())
            {
                // 统计启用的物理网卡，排除回环和常见虚拟网卡，减少 VPN 重复计数。
                if (adapter.OperationalStatus != OperationalStatus.Up ||
                    adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                    adapter.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                {
                    continue;
                }
                string description = adapter.Description.ToLowerInvariant();
                if (new[] { "virtual", "vpn", "tap-", "tun ", "wireguard", "hyper-v" }.Any(description.Contains))
                {
                    continue;
                }
                try
                {
                    IPv4InterfaceStatistics statistics = adapter.GetIPv4Statistics();
                    long[] previous;
                    if (networkBaseline.TryGetValue(adapter.Id, out previous) && interval > 0)
                    {
                        sample.NetworkReceive += Math.Max(0, statistics.BytesReceived - previous[0]) / interval;
                        sample.NetworkSend += Math.Max(0, statistics.BytesSent - previous[1]) / interval;
                    }
                    networkBaseline[adapter.Id] = new[] { statistics.BytesReceived, statistics.BytesSent };
                    currentAdapters.Add(adapter.Id);
                }
                catch (NetworkInformationException)
                {
                    // 网卡在读取期间被拔出时，下一次采样重新建立基线。
                }
            }
            foreach (string missing in networkBaseline.Keys.Where(key => !currentAdapters.Contains(key)).ToArray())
            {
                networkBaseline.Remove(missing);
            }
            previousSeconds = seconds;

            if (counters.Collect())
            {
                sample.DiskRead = counters.Sum("read");
                sample.DiskWrite = counters.Sum("write");
                Dictionary<string, double> engines = counters.Read("gpu");
                if (engines != null)
                {
                    // 多进程共享同一物理引擎，先按适配器和引擎合计，再取最忙引擎。
                    Dictionary<string, double> grouped = new Dictionary<string, double>();
                    foreach (KeyValuePair<string, double> engine in engines)
                    {
                        int adapterStart = engine.Key.IndexOf("luid_", StringComparison.OrdinalIgnoreCase);
                        string key = adapterStart >= 0 ? engine.Key.Substring(adapterStart) : engine.Key;
                        double usage;
                        grouped.TryGetValue(key, out usage);
                        grouped[key] = usage + engine.Value;
                    }
                    sample.GpuPercent = grouped.Count == 0 ? 0 : Math.Min(100, grouped.Values.Max());
                }
            }
            return sample;
        }

        public void Dispose()
        {
            counters.Dispose();
        }
    }

    /// <summary>封装 PDH 英文路径，兼容中文 Windows；不可用的计数器返回空值。</summary>
    internal sealed class PdhQuery : IDisposable
    {
        private IntPtr query;
        private readonly Dictionary<string, IntPtr> handles = new Dictionary<string, IntPtr>();
        private const uint FormatDouble = 0x00000200;
        private const uint MoreData = 0x800007D2;

        public PdhQuery()
        {
            NativeMethods.PdhOpenQuery(null, IntPtr.Zero, out query);
        }

        public void Add(string key, string path)
        {
            IntPtr counter;
            if (query != IntPtr.Zero && NativeMethods.PdhAddEnglishCounter(query, path, IntPtr.Zero, out counter) == 0)
            {
                handles[key] = counter;
            }
        }

        public bool Collect()
        {
            return query != IntPtr.Zero && NativeMethods.PdhCollectQueryData(query) == 0;
        }

        public double? Sum(string key)
        {
            Dictionary<string, double> values = Read(key);
            return values == null ? (double?)null : values.Values.Sum();
        }

        /// <summary>读取动态实例数组，包含采样间新建的 GPU 进程。</summary>
        public Dictionary<string, double> Read(string key)
        {
            IntPtr handle;
            if (!handles.TryGetValue(key, out handle))
            {
                return null;
            }
            uint size = 0;
            uint count = 0;
            uint status = NativeMethods.PdhGetFormattedCounterArray(handle, FormatDouble, ref size, ref count, IntPtr.Zero);
            if (status != MoreData || size == 0)
            {
                return null;
            }
            // 实例数量可能在两次调用之间变化；有限重试，不阻塞界面刷新。
            for (int attempt = 0; attempt < 3; attempt++)
            {
                IntPtr buffer = Marshal.AllocHGlobal(checked((int)size));
                try
                {
                    status = NativeMethods.PdhGetFormattedCounterArray(handle, FormatDouble, ref size, ref count, buffer);
                    if (status == MoreData)
                    {
                        continue;
                    }
                    if (status != 0)
                    {
                        return null;
                    }
                    Dictionary<string, double> values = new Dictionary<string, double>();
                    int itemSize = Marshal.SizeOf(typeof(NativeMethods.CounterItem));
                    for (int index = 0; index < count; index++)
                    {
                        NativeMethods.CounterItem item = (NativeMethods.CounterItem)Marshal.PtrToStructure(
                            IntPtr.Add(buffer, index * itemSize), typeof(NativeMethods.CounterItem));
                        if ((item.Value.Status == 0 || item.Value.Status == 1) &&
                            !double.IsNaN(item.Value.Number) && !double.IsInfinity(item.Value.Number))
                        {
                            values[Marshal.PtrToStringUni(item.Name)] = Math.Max(0, item.Value.Number);
                        }
                    }
                    return values;
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
            }
            return null;
        }

        public void Dispose()
        {
            if (query != IntPtr.Zero)
            {
                NativeMethods.PdhCloseQuery(query);
                query = IntPtr.Zero;
            }
        }
    }

    /// <summary>Windows 原生采样接口与对齐后的数据结构。</summary>
    internal static class NativeMethods
    {
        [StructLayout(LayoutKind.Sequential)]
        internal struct CpuTime
        {
            public uint Low;
            public uint High;
            public ulong Value { get { return ((ulong)High << 32) | Low; } }
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct MemoryStatus
        {
            public uint Length;
            public uint Load;
            public ulong TotalPhysical;
            public ulong AvailablePhysical;
            public ulong TotalPageFile;
            public ulong AvailablePageFile;
            public ulong TotalVirtual;
            public ulong AvailableVirtual;
            public ulong AvailableExtendedVirtual;
        }

        [StructLayout(LayoutKind.Explicit, Size = 16)]
        internal struct CounterValue
        {
            [FieldOffset(0)] public uint Status;
            [FieldOffset(8)] public double Number;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct CounterItem
        {
            public IntPtr Name;
            public CounterValue Value;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetSystemTimes(out CpuTime idle, out CpuTime kernel, out CpuTime user);
        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        internal static extern uint PdhOpenQuery(string source, IntPtr userData, out IntPtr query);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        internal static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr userData, out IntPtr counter);
        [DllImport("pdh.dll")]
        internal static extern uint PdhCollectQueryData(IntPtr query);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode, EntryPoint = "PdhGetFormattedCounterArrayW")]
        internal static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref uint size, ref uint count, IntPtr items);
        [DllImport("pdh.dll")]
        internal static extern uint PdhCloseQuery(IntPtr query);
        [DllImport("user32.dll")]
        internal static extern bool ReleaseCapture();
        [DllImport("user32.dll")]
        internal static extern IntPtr SendMessage(IntPtr window, int message, IntPtr parameter, IntPtr extra);
    }
}
