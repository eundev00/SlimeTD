using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

// 서버 SlimeTD.Server.Data.CsvReader와 같은 규칙이다 (UTF-8 BOM, CRLF, 1줄은 열 이름, 따옴표 안의 쉼표·"" 이스케이프)
public static class CsvSheet
{
    public static IReadOnlyList<CsvRecord> Parse(string sheet, string text)
    {
        List<List<string>> records = ParseRecords(text);
        if (records.Count == 0)
            throw new InvalidDataException($"열 이름 줄이 없습니다: {sheet}.csv");

        List<string> header = records[0];
        var rows = new List<CsvRecord>(records.Count - 1);
        for (int i = 1; i < records.Count; i++)
        {
            var values = new Dictionary<string, string>();
            for (int c = 0; c < header.Count; c++)
                values[header[c]] = c < records[i].Count ? records[i][c] : "";
            rows.Add(new CsvRecord(sheet, i + 1, values));
        }
        return rows;
    }

    private static List<List<string>> ParseRecords(string text)
    {
        if (text.Length > 0 && text[0] == '﻿')
            text = text.Substring(1);

        var records = new List<List<string>>();
        var cells = new List<string>();
        var field = new StringBuilder();
        bool inQuotes = false;
        bool hasContent = false;

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (inQuotes)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"')
                {
                    field.Append('"');
                    i++;
                }
                else if (c == '"')
                {
                    inQuotes = false;
                }
                else
                {
                    field.Append(c);
                }
                continue;
            }

            switch (c)
            {
                case '"':
                    inQuotes = true;
                    hasContent = true;
                    break;
                case ',':
                    cells.Add(field.ToString());
                    field.Clear();
                    hasContent = true;
                    break;
                case '\r':
                    break;
                case '\n':
                    EndRecord();
                    break;
                default:
                    field.Append(c);
                    hasContent = true;
                    break;
            }
        }
        EndRecord();
        return records;

        void EndRecord()
        {
            cells.Add(field.ToString());
            field.Clear();
            if (hasContent)
                records.Add(cells);
            cells = new List<string>();
            hasContent = false;
        }
    }
}

public sealed class CsvRecord
{
    private readonly IReadOnlyDictionary<string, string> _values;

    public string Sheet { get; }
    public int Line { get; }

    public CsvRecord(string sheet, int line, IReadOnlyDictionary<string, string> values)
    {
        Sheet = sheet;
        Line = line;
        _values = values;
    }

    public string Text(string column)
    {
        if (!_values.TryGetValue(column, out string value))
            throw Error(column, "열이 없습니다");
        return value;
    }

    public int Int(string column)
        => int.TryParse(Text(column), out int value) ? value : throw Error(column, $"정수가 아닙니다: '{Text(column)}'");

    public long Long(string column)
        => long.TryParse(Text(column), out long value) ? value : throw Error(column, $"정수가 아닙니다: '{Text(column)}'");

    public double Double(string column)
        => double.TryParse(Text(column), NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
            ? value
            : throw Error(column, $"숫자가 아닙니다: '{Text(column)}'");

    public double Double(string column, double whenEmpty) => Text(column) == "" ? whenEmpty : Double(column);

    public bool Flag(string column, bool whenEmpty)
    {
        switch (Text(column))
        {
            case "": return whenEmpty;
            case "1": return true;
            case "0": return false;
            default: throw Error(column, $"1 또는 0이어야 합니다: '{Text(column)}'");
        }
    }

    private InvalidDataException Error(string column, string message) => new InvalidDataException($"{Sheet}.csv:{Line} [{column}] {message}");
}
