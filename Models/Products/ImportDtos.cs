namespace ShopApi.B2.Models;

public record ImportRowError(int Row, Dictionary<string, string> Data, List<string> Messages);
public record ImportResult(int TotalRows, int Created, int Updated, int Failed, List<ImportRowError> Errors);