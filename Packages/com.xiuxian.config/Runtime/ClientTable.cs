using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace XiuXian.Config
{
    // 生成的表共用同一个加载入口。请在 Unity 主线程查询。
    public sealed class ClientTable<T> where T : class
    {
        private readonly string name;
        private readonly ulong schema;
        private readonly Func<BinaryReader, T> readRow;
        private readonly Func<T, int> key;
        private Dictionary<int, T> rows;

        internal ClientTable(string name, ulong schema, Func<BinaryReader, T> readRow, Func<T, int> key)
        {
            this.name = name;
            this.schema = schema;
            this.readRow = readRow;
            this.key = key;
        }

        public IReadOnlyList<T> Rows
        {
            get
            {
                if (rows == null) rows = Load();
                return ordered;
            }
        }
        private IReadOnlyList<T> ordered;

        public T Find(int id) => TryGet(id, out var row) ? row : null;

        public T Get(int id) => Find(id) ?? throw new InvalidDataException($"{name} 缺少配置 {id}");

        public bool TryGet(int id, out T value)
        {
            if (rows == null) rows = Load();
            return rows.TryGetValue(id, out value);
        }

        private Dictionary<int, T> Load()
        {
            var asset = Resources.Load<TextAsset>("GameConfig/" + name);
            if (asset == null) throw new InvalidDataException("找不到客户端配置表 " + name);
            using var stream = new MemoryStream(asset.bytes, false);
            using var reader = new BinaryReader(stream);
            // 文件头为 XCF1，随后是按表名、字段顺序及类型生成的结构指纹。
            if (reader.ReadUInt32() != 0x31464358 || reader.ReadUInt64() != schema)
                throw new InvalidDataException(name + " 的配置与读取代码版本不匹配");
            int count = ConfigBinary.ReadCount(reader);
            var result = new Dictionary<int, T>(count);
            var records = new T[count];
            for (int i = 0; i < count; i++)
            {
                T row = readRow(reader);
                result.Add(key(row), row);
                records[i] = row;
            }
            if (stream.Position != stream.Length) throw new InvalidDataException(name + " 的配置长度错误");
            ordered = Array.AsReadOnly(records);
            return result;
        }

        internal void Clear()
        {
            rows = null;
            ordered = null;
        }
    }

    internal static class ConfigBinary
    {
        internal static int ReadCount(BinaryReader reader)
        {
            int count = reader.ReadInt32();
            if (count < 0 || count > reader.BaseStream.Length - reader.BaseStream.Position)
                throw new InvalidDataException("客户端配置的记录长度无效");
            return count;
        }

        internal static string ReadString(BinaryReader reader)
        {
            int length = ReadCount(reader);
            return Encoding.UTF8.GetString(reader.ReadBytes(length));
        }

        internal static T[] ReadArray<T>(BinaryReader reader, Func<BinaryReader, T> read)
        {
            var result = new T[ReadCount(reader)];
            for (int i = 0; i < result.Length; i++) result[i] = read(reader);
            return result;
        }
    }

    // 与 TSV 的 TypIDVal 单元格对应，配置程序集可以独立加载。
    public sealed class ConfigEffect
    {
        public readonly string Typ;
        public readonly int ID;
        public readonly long Val;
        public readonly int Pro;

        internal ConfigEffect(BinaryReader reader)
        {
            Typ = ConfigBinary.ReadString(reader);
            ID = reader.ReadInt32();
            Val = reader.ReadInt64();
            Pro = reader.ReadInt32();
        }
    }

    /// <summary>通用奖励条目，资源类型由 ItemCfg.type 决定。</summary>
    public sealed class ConfigReward
    {
        public readonly int ID;
        public readonly long Count;

        internal ConfigReward(BinaryReader reader)
        {
            ID = reader.ReadInt32();
            Count = reader.ReadInt64();
        }
    }
}
