namespace Nepenthes.Application.Common.Contracts;

public sealed record SetActiveRequest(bool IsActive);

public sealed record GeneratedFile(byte[] Content, string ContentType, string FileName);
