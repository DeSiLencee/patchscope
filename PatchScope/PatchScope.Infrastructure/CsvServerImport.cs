using System.Text;
using Microsoft.EntityFrameworkCore;
using PatchScope.Core;

namespace PatchScope.Infrastructure;

public sealed record ImportRow(int Number, string DisplayName, ServerRegistration? Registration, string? Error);

public sealed class CsvServerImport(PatchScopeDbContext database)
{
    public const int MaxBytes = 1024 * 1024;
    public const int MaxRows = 1000;
    public const string Header = "Hostname,ManagementAddress,DisplayName,Environment,Group,Description";

    public async Task<IReadOnlyList<ImportRow>> PreviewAsync(Stream stream, CancellationToken cancellationToken)
    {
        using var bytes = new MemoryStream();
        var buffer = new byte[8192];
        int count;
        while ((count = await stream.ReadAsync(buffer, cancellationToken)) != 0)
        {
            if (bytes.Length + count > MaxBytes)
                throw new ValidationFailure("CSV files must be 1 MB or smaller.");
            bytes.Write(buffer, 0, count);
        }

        try
        {
            var contents = new UTF8Encoding(false, true).GetString(bytes.GetBuffer(), 0, (int)bytes.Length);
            return await ParseAsync(contents.StartsWith('\uFEFF') ? contents[1..] : contents, cancellationToken);
        }
        catch (DecoderFallbackException)
        {
            throw new ValidationFailure("The file is malformed. Use UTF-8 CSV and the supplied template.");
        }
    }

    private async Task<IReadOnlyList<ImportRow>> ParseAsync(string contents, CancellationToken cancellationToken)
    {
        using var records = ReadRecords(contents).GetEnumerator();
        if (!records.MoveNext() || !records.Current.Fields.SequenceEqual(Header.Split(',')))
            throw new ValidationFailure("The CSV header must match the template exactly.");

        var groups = await database.Groups.ToDictionaryAsync(group => group.NormalizedName, group => group.Id,
            cancellationToken);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var rows = new List<ImportRow>();
        while (records.MoveNext())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (rows.Count == MaxRows)
                throw new ValidationFailure("CSV files may contain up to 1000 data rows.");
            var (number, fields) = records.Current;
            if (fields.Count != 6)
                throw new ValidationFailure($"CSV line {number} must have six columns.");

            var label = fields[2].Length <= 120 ? fields[2] : "";
            try
            {
                var environment = fields[3].Trim().Replace(" ", "", StringComparison.Ordinal);
                if (!Enum.GetNames<ServerEnvironment>().Any(name => name.Equals(environment, StringComparison.OrdinalIgnoreCase)))
                    throw new ValidationFailure("Select a valid environment.");
                var group = ServerRegistration.Optional(fields[4], 100, "Group");
                long? groupId = group is null ? null : groups.TryGetValue(group.ToUpperInvariant(), out var id)
                    ? id : throw new ValidationFailure("The group does not exist.");
                var input = ServerRegistration.Validate(new(fields[0], fields[1], fields[2],
                    Enum.Parse<ServerEnvironment>(environment, true), groupId, fields[5], null, null, null));

                if (!seen.Add(input.ManagementAddress) || await database.Servers.AnyAsync(
                    server => server.ManagementAddress == input.ManagementAddress, cancellationToken))
                    throw new ValidationFailure("Duplicate management address.");
                rows.Add(new ImportRow(number, label, input, null));
            }
            catch (ValidationFailure error)
            {
                rows.Add(new ImportRow(number, label, null, error.Message));
            }
        }

        if (rows.Count == 0)
            throw new ValidationFailure("The CSV contains no server rows.");
        return rows;
    }

    private static IEnumerable<(int Line, List<string> Fields)> ReadRecords(string content)
    {
        var position = 0;
        var line = 1;
        while (position < content.Length)
        {
            var recordLine = line;
            var fields = new List<string>(6);
            while (true)
            {
                if (fields.Count == 6)
                    throw new ValidationFailure($"CSV line {recordLine} must have six columns.");

                fields.Add(ReadField(content, ref position, ref line));
                if (position == content.Length)
                    break;
                if (content[position] == ',')
                {
                    position++;
                    continue;
                }
                if (content[position] is not ('\r' or '\n'))
                    throw new ValidationFailure($"CSV line {recordLine} contains invalid quoting.");

                AdvanceNewline(content, ref position, ref line);
                break;
            }
            yield return (recordLine, fields);
        }
    }

    private static string ReadField(string content, ref int position, ref int line)
    {
        if (position == content.Length || content[position] != '"')
        {
            var start = position;
            while (position < content.Length && content[position] is not (',' or '\r' or '\n'))
            {
                if (content[position] == '"')
                    throw new ValidationFailure($"CSV line {line} contains invalid quoting.");
                position++;
            }
            return content[start..position];
        }

        position++;
        var field = new StringBuilder();
        while (position < content.Length)
        {
            var character = content[position];
            if (character == '"')
            {
                position++;
                if (position == content.Length || content[position] != '"')
                    return field.ToString();
                field.Append('"');
                position++;
            }
            else if (character is '\r' or '\n')
            {
                AdvanceNewline(content, ref position, ref line);
                field.Append('\n');
            }
            else
            {
                field.Append(character);
                position++;
            }
        }

        throw new ValidationFailure("The CSV contains an unterminated quoted field.");
    }

    private static void AdvanceNewline(string content, ref int position, ref int line)
    {
        if (content[position++] == '\r' && position < content.Length && content[position] == '\n')
            position++;
        line++;
    }
}
