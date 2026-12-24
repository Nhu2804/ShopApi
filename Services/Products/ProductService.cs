using ClosedXML.Excel;
using Microsoft.Extensions.Options;
using ShopApi.B2.Models;
using ShopApi.B2.Repositories;
using System.Globalization;

namespace ShopApi.B2.Services;

public class ProductService : IProductService
{
    private readonly IProductRepository _repo;
    private readonly ICategoryRepository _categories;
    private readonly PagingOptions _paging;
    private readonly ILogger<ProductService> _log;
    private readonly IReviewRepository _reviews;

    // Container đưa 4 thứ này vào (constructor injection)
    public ProductService(IProductRepository repo, ICategoryRepository categories, 
                          IOptions<PagingOptions> paging, ILogger<ProductService> log, IReviewRepository reviews)
    {
        _repo = repo;
        _categories = categories;
        _paging = paging.Value;
        _log = log;
        _reviews = reviews;
    }

    // Lấy điểm của NHIỀU sản phẩm bằng MỘT truy vấn
    private async Task<Dictionary<int, RatingSummary>> GetSummariesAsync(IEnumerable<int> productIds, CancellationToken ct)
    {
        var ids = productIds.Distinct().ToList();
        if (ids.Count == 0) return new();

        var counts = await _reviews.GetRatingCountsAsync(ids, ct);
        return counts.GroupBy(c => c.ProductId)
                     .ToDictionary(g => g.Key, g => ReviewService.BuildSummary(g));
    }

    // Gắn điểm vào một ProductResponse (không có đánh giá thì giữ null và 0)
    private static ProductResponse WithRating(ProductResponse p, Dictionary<int, RatingSummary> summaries)
        => summaries.TryGetValue(p.Id, out var s) ? p with { AverageRating = s.Average, ReviewCount = s.Count } : p;

    public async Task<PagedResult<ProductResponse>> SearchAsync(string? keyword, decimal? maxPrice, int? categoryId,
                                                            string? sort, int? page, int? size, CancellationToken ct)
    {
        // Chuẩn hóa page/size bằng hàm dùng chung 
        var (p, s) = PagingHelper.Normalize(page, size, _paging);

        // Tách tuple: items là danh sách của trang này, total là tổng số khớp bộ lọc
        var (items, total) = await _repo.SearchAsync(keyword, maxPrice, categoryId, sort, p, s, ct);

        var responses = items.Select(ToResponse).ToList();                         
        var summaries = await GetSummariesAsync(responses.Select(r => r.Id), ct);   
        responses = responses.Select(r => WithRating(r, summaries)).ToList();
        return new PagedResult<ProductResponse>(responses, p, s, total);            
    }

    public async Task<ServiceResult<ProductResponse>> GetByIdAsync(int id, CancellationToken ct)
    {
        var product = await _repo.GetByIdAsync(id, ct);
        if (product is null)
            return ServiceResult<ProductResponse>.Fail(ResultStatus.NotFound, "Không tìm thấy sản phẩm");

        var response = ToResponse(product);
        var summaries = await GetSummariesAsync(new[] { response.Id }, ct);
        return ServiceResult<ProductResponse>.Success(WithRating(response, summaries));
    }

    public async Task<ServiceResult<ProductResponse>> CreateAsync(CreateProductRequest req, CancellationToken ct)
    {
        var error = Validate(req.Name, req.Price);
        if (error is not null)
            return ServiceResult<ProductResponse>.Fail(ResultStatus.Invalid, error);

        if (!await _categories.ExistsAsync(req.CategoryId, ct))      
            return ServiceResult<ProductResponse>.Fail(ResultStatus.Invalid, "CategoryId không tồn tại");

        var created = await _repo.AddAsync(req.Name.Trim(), req.Price, req.CategoryId, req.Stock, ct);
        _log.LogInformation("Đã tạo sản phẩm {Id} - {Name}", created.Id, created.Name);   // dùng {Tên}, không dùng $""
        return ServiceResult<ProductResponse>.Success(ToResponse(created));
    }

    public async Task<ServiceResult<ProductResponse>> UpdateAsync(int id, UpdateProductRequest req, CancellationToken ct)
    {
        var error = Validate(req.Name, req.Price);    // kiểm tra dữ liệu trước (400), rồi mới tìm (404)
        if (error is not null)
            return ServiceResult<ProductResponse>.Fail(ResultStatus.Invalid, error);

        if (!await _categories.ExistsAsync(req.CategoryId, ct))     
            return ServiceResult<ProductResponse>.Fail(ResultStatus.Invalid, "CategoryId không tồn tại");

        var updated = await _repo.UpdateAsync(id, req.Name.Trim(), req.Price, req.CategoryId, req.Stock, ct);
        if (updated is null)
            return ServiceResult<ProductResponse>.Fail(ResultStatus.NotFound, "Không tìm thấy sản phẩm");

        var response = ToResponse(updated);
        var summaries = await GetSummariesAsync(new[] { response.Id }, ct);
        return ServiceResult<ProductResponse>.Success(WithRating(response, summaries));
    }

    public async Task<ServiceResult<bool>> DeleteAsync(int id, CancellationToken ct)
    {
        var deleted = await _repo.DeleteAsync(id, ct);
        return deleted
            ? ServiceResult<bool>.Success(true)
            : ServiceResult<bool>.Fail(ResultStatus.NotFound, "Không tìm thấy sản phẩm");
    }

    // MỘT chỗ kiểm tra duy nhất, dùng cho cả POST và PUT
    private static string? Validate(string? name, decimal price)
    {
        if (string.IsNullOrWhiteSpace(name)) return "Name là bắt buộc";
        if (price <= 0) return "Price phải lớn hơn 0";
        return null;
    }

    // Product (nội bộ) -> ProductResponse (trả ra)
    private static ProductResponse ToResponse(Product p) => new(p.Id, p.Name, p.Price, p.Stock, p.CategoryId, p.Category?.Name);

    // ===================== IMPORT EXCEL =====================
    private const int MaxImportRows = 1000;
    private static readonly string[] ImportHeaders = { "Id", "Name", "Price", "CategoryId", "Stock" };

    private class ImportRow
    {
        public int Row { get; init; }                                      // số dòng thật trong Excel
        public Dictionary<string, string> Data { get; init; } = new();    // chuỗi gốc trong ô, để trả lại cho người dùng xem
        public int? Id { get; set; }                                       // null = tạo mới
        public string Name { get; init; } = "";
        public decimal? Price { get; set; }
        public int? CategoryId { get; set; }
        public int? Stock { get; set; }
        public List<string> Messages { get; } = new();                     // mọi lỗi của dòng này
    }

    public async Task<ServiceResult<ImportResult>> ImportAsync(Stream file, CancellationToken ct)
    {
        List<ImportRow> rows;
        string? fatal;

        try
        {
            using var ms = new MemoryStream();
            await file.CopyToAsync(ms, ct);
            ms.Position = 0;
            (rows, fatal) = ReadRows(ms);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.LogWarning(ex, "Không đọc được file import");
            return ServiceResult<ImportResult>.Fail(ResultStatus.Invalid, "File không phải Excel (.xlsx) hợp lệ");
        }

        if (fatal is not null)
            return ServiceResult<ImportResult>.Fail(ResultStatus.Invalid, fatal);
        if (rows.Count == 0)
            return ServiceResult<ImportResult>.Fail(ResultStatus.Invalid, "File không có dữ liệu");

        // 1. Danh mục phải tồn tại (mỗi CategoryId khác nhau chỉ hỏi database 1 lần)
        var categoryOk = new Dictionary<int, bool>();
        foreach (var id in rows.Where(r => r.CategoryId is not null).Select(r => r.CategoryId!.Value).Distinct())
            categoryOk[id] = await _categories.ExistsAsync(id, ct);
        foreach (var r in rows)
            if (r.CategoryId is int cid && !categoryOk[cid])
                r.Messages.Add($"CategoryId {cid} không tồn tại.");

        // 2. Id trùng nhau trong file (giữ dòng đầu, các dòng sau báo lỗi)
        var firstRowOfId = new Dictionary<int, int>();
        foreach (var r in rows.Where(x => x.Id is not null))
        {
            var id = r.Id!.Value;
            if (!firstRowOfId.TryAdd(id, r.Row))
                r.Messages.Add($"Id {id} trùng với dòng {firstRowOfId[id]} trong file.");
        }

        // 3. Dòng có Id: sản phẩm phải tồn tại
        var wantedIds = rows.Where(r => r.Id is not null).Select(r => r.Id!.Value).Distinct().ToList();
        var existing = wantedIds.Count == 0
            ? new Dictionary<int, Product>()
            : (await _repo.GetByIdsAsync(wantedIds, ct)).ToDictionary(p => p.Id);
        foreach (var r in rows.Where(x => x.Id is not null))
            if (!existing.ContainsKey(r.Id!.Value))
                r.Messages.Add($"Không tìm thấy sản phẩm có Id {r.Id}.");

        // 4. Dòng không có Id (tạo mới): tên không được trùng sản phẩm đang có hoặc dòng tạo mới phía trên
        var existingNames = new HashSet<string>(await _repo.GetAllNamesAsync(ct), StringComparer.OrdinalIgnoreCase);
        var newNames = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in rows.Where(x => x.Id is null && x.Name.Length > 0))
        {
            if (existingNames.Contains(r.Name))
                r.Messages.Add($"Sản phẩm '{r.Name}' đã tồn tại. Nếu muốn sửa, hãy điền Id.");
            else if (!newNames.TryAdd(r.Name, r.Row))
                r.Messages.Add($"Tên '{r.Name}' trùng với dòng {newNames[r.Name]} trong file.");
        }

        // 5. Áp dụng các dòng hợp lệ
        var good = rows.Where(r => r.Messages.Count == 0).ToList();
        int created = 0, updated = 0;

        if (good.Count > 0)
        {
            var toAdd = new List<Product>();
            foreach (var r in good)
            {
                if (r.Id is int id)
                {
                    var product = existing[id];             // đang được EF theo dõi, gán là tự thành UPDATE
                    product.Name = r.Name;
                    product.Price = r.Price!.Value;
                    product.CategoryId = r.CategoryId!.Value;
                    product.Stock = r.Stock!.Value;
                    updated++;
                }
                else
                {
                    toAdd.Add(new Product
                    {
                        Name = r.Name,
                        Price = r.Price!.Value,
                        CategoryId = r.CategoryId!.Value,
                        Stock = r.Stock!.Value
                    });
                    created++;
                }
            }

            if (!await _repo.SaveImportAsync(toAdd, ct))
                return ServiceResult<ImportResult>.Fail(ResultStatus.Conflict,
                    "Tồn kho vừa bị thay đổi bởi người khác, chưa lưu gì, vui lòng thử lại");
        }

        var errors = rows.Where(r => r.Messages.Count > 0)
                         .Select(r => new ImportRowError(r.Row, r.Data, r.Messages))
                         .ToList();
        var result = new ImportResult(rows.Count, created, updated, errors.Count, errors);

        _log.LogInformation("Import: {Created} tạo mới, {Updated} cập nhật, {Failed} lỗi", created, updated, errors.Count);

        // Không dòng nào được nhập thì trả Invalid (400), nhưng vẫn kèm chi tiết lỗi
        return good.Count == 0
            ? new ServiceResult<ImportResult>(ResultStatus.Invalid, result, "Không có dòng nào hợp lệ")
            : ServiceResult<ImportResult>.Success(result);
    }

    private static (List<ImportRow> Rows, string? Fatal) ReadRows(Stream stream)
    {
        var rows = new List<ImportRow>();
        using var wb = new XLWorkbook(stream);
        var ws = wb.Worksheets.First();

        for (var c = 1; c <= ImportHeaders.Length; c++)
        {
            if (!string.Equals(ws.Cell(1, c).GetString().Trim(), ImportHeaders[c - 1], StringComparison.OrdinalIgnoreCase))
                return (rows, $"Dòng 1 phải là tiêu đề: {string.Join(", ", ImportHeaders)}");
        }

        var last = ws.LastRowUsed()?.RowNumber() ?? 1;
        if (last - 1 > MaxImportRows)
            return (rows, $"Tối đa {MaxImportRows} dòng dữ liệu");

        for (var r = 2; r <= last; r++)
        {
            if (ws.Row(r).IsEmpty()) continue;           // bỏ qua dòng trống
            rows.Add(ParseRow(ws, r));
        }
        return (rows, null);
    }

    // Đọc 1 dòng và gom MỌI lỗi của dòng đó (kiểu dữ liệu + luật nghiệp vụ)
    private static ImportRow ParseRow(IXLWorksheet ws, int r)
    {
        var rawName = ws.Cell(r, 2).GetString().Trim();

        var row = new ImportRow
        {
            Row = r,
            Name = rawName,
            Data = new Dictionary<string, string>
            {
                ["id"] = ws.Cell(r, 1).GetString().Trim(),
                ["name"] = rawName,
                ["price"] = ws.Cell(r, 3).GetString().Trim(),
                ["categoryId"] = ws.Cell(r, 4).GetString().Trim(),
                ["stock"] = ws.Cell(r, 5).GetString().Trim()
            }
        };

        // Id: để trống = tạo mới; có giá trị thì phải là số nguyên dương
        if (!ws.Cell(r, 1).IsEmpty())
        {
            var id = ReadNumber(ws.Cell(r, 1), "Id", whole: true, row.Messages);
            if (id is <= 0) row.Messages.Add("Id phải lớn hơn 0.");
            else row.Id = (int?)id;
        }

        if (row.Name.Length == 0) row.Messages.Add("Name là bắt buộc.");
        else if (row.Name.Length > 200) row.Messages.Add($"Name tối đa 200 ký tự (hiện có {row.Name.Length}).");

        row.Price = ReadNumber(ws.Cell(r, 3), "Price", whole: false, row.Messages);
        if (row.Price is <= 0) row.Messages.Add("Price phải lớn hơn 0.");

        row.CategoryId = (int?)ReadNumber(ws.Cell(r, 4), "CategoryId", whole: true, row.Messages);

        row.Stock = (int?)ReadNumber(ws.Cell(r, 5), "Stock", whole: true, row.Messages);
        if (row.Stock is < 0) row.Messages.Add("Stock không được âm."); 

        return row;
    }

    private static decimal? ReadNumber(IXLCell cell, string column, bool whole, List<string> messages)
    {
        if (cell.IsEmpty())
        {
            messages.Add($"{column} là bắt buộc (ô đang trống).");
            return null;
        }
        if (!TryNumber(cell, out var d))
        {
            messages.Add($"{column} phải là số.");
            return null;
        }
        if (whole && (d != Math.Truncate(d) || d < int.MinValue || d > int.MaxValue))
        {
            messages.Add($"{column} phải là số nguyên.");
            return null;
        }
        return d;
    }

    private static bool TryNumber(IXLCell cell, out decimal value)
    {
        value = 0;
        if (cell.DataType == XLDataType.Number)          // ô Excel dạng số
        {
            value = (decimal)cell.GetDouble();
            return true;
        }
        // ô dạng chữ nhưng nội dung là số (ví dụ '250000')
        return decimal.TryParse(cell.GetString().Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out value);
    }

    // Số dòng tối đa cho một lần xuất
    private const int MaxExportRows = 10_000;

    public async Task<byte[]> ExportAsync(CancellationToken ct)
    {
        var products = await _repo.GetAllForExportAsync(MaxExportRows, ct);

        using var wb = new XLWorkbook();                 // tạo một file Excel mới trong bộ nhớ
        var ws = wb.Worksheets.Add("Products");          // thêm một sheet tên "Products"

        // --- Dòng 1: tiêu đề. 5 cột đầu GIỐNG HỆT file import để nhập lại được ---
        for (var c = 0; c < ImportHeaders.Length; c++)
            ws.Cell(1, c + 1).Value = ImportHeaders[c];  // Id, Name, Price, CategoryId, Stock
        ws.Cell(1, 6).Value = "CategoryName";            // cột thêm để dễ đọc (import sẽ bỏ qua cột này)

        // --- Từ dòng 2: mỗi sản phẩm một dòng ---
        var row = 2;
        foreach (var p in products)
        {
            ws.Cell(row, 1).Value = p.Id;
            ws.Cell(row, 2).Value = p.Name;
            ws.Cell(row, 3).Value = p.Price;
            ws.Cell(row, 4).Value = p.CategoryId;
            ws.Cell(row, 5).Value = p.Stock;
            ws.Cell(row, 6).Value = p.Category?.Name ?? "";
            row++;
        }

        // --- Định dạng cho dễ nhìn ---
        ws.Row(1).Style.Font.Bold = true;                       // tiêu đề in đậm
        ws.Column(3).Style.NumberFormat.Format = "#,##0";       // giá hiển thị 150,000 (giá trị bên trong vẫn là số)
        ws.SheetView.FreezeRows(1);                             // cố định dòng tiêu đề khi cuộn
        ws.Columns().AdjustToContents();                        // tự giãn độ rộng cột

        // --- Ghi file ra bộ nhớ rồi lấy mảng byte ---
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }
}