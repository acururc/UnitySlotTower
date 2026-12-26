using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace UnitySlotTower.Flow
{
    /// <summary>
    /// 1周分のプレイの記録ファイル（spec 038）。1行に1つの出来事を JSON で書く（*.jsonl）。1行ごとに書き出すので、途中で閉じても残る。
    /// 書けなければ警告を1回だけ出して以後は何もしない（FR-005）。
    /// </summary>
    public sealed class PlayLogFile : IDisposable
    {
        /// <summary>残す周の数（FR-004）。</summary>
        public const int KeepFiles = 20;

        private readonly StringBuilder _line = new StringBuilder(256);
        private StreamWriter _writer;

        /// <summary>書き込み先。作れなかったら null。</summary>
        public string FilePath { get; private set; }

        public PlayLogFile(string directory)
        {
            try
            {
                Directory.CreateDirectory(directory);
                var name = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
                var path = Path.Combine(directory, name + ".jsonl");
                _writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
                FilePath = path;
                // 名前が日時なので、名前の順が古い順。
                foreach (var old in Directory.GetFiles(directory, "*.jsonl").OrderByDescending(f => f, StringComparer.Ordinal).Skip(KeepFiles))
                {
                    File.Delete(old);
                }
            }
            catch (Exception e)
            {
                // 古いファイルを消せないだけなら書き続ける。
                if (_writer == null) Fail(e);
                else Debug.LogWarning($"古いプレイの記録を消せない: {e.Message}");
            }
        }

        /// <summary>1行を始める。続けて <see cref="Add(string,string)"/> などで足し、<see cref="End"/> で書く。</summary>
        public PlayLogFile Begin(string kind)
        {
            _line.Clear();
            _line.Append("{\"e\":\"").Append(kind).Append('"');
            return this;
        }

        /// <summary>value は表の id など、引用符を含まない短い文字列だけ。</summary>
        public PlayLogFile Add(string key, string value)
        {
            _line.Append(",\"").Append(key).Append("\":\"").Append(value).Append('"');
            return this;
        }

        public PlayLogFile Add(string key, int value)
        {
            _line.Append(",\"").Append(key).Append("\":").Append(value.ToString(CultureInfo.InvariantCulture));
            return this;
        }

        public PlayLogFile Add(string key, double value)
        {
            _line.Append(",\"").Append(key).Append("\":").Append(value.ToString("0.##", CultureInfo.InvariantCulture));
            return this;
        }

        public PlayLogFile Add(string key, bool value)
        {
            _line.Append(",\"").Append(key).Append("\":").Append(value ? "true" : "false");
            return this;
        }

        public void End()
        {
            if (_writer == null) return;
            try
            {
                _writer.WriteLine(_line.Append('}').ToString());
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        public void Dispose()
        {
            try
            {
                _writer?.Dispose();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"プレイの記録を閉じられない: {e.Message}");
            }

            _writer = null;
        }

        private void Fail(Exception e)
        {
            Debug.LogWarning($"プレイの記録を書けない（ゲームは続ける）: {e.Message}");
            Dispose();
        }
    }
}
