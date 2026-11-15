using System;
using System.Collections.Generic;
using System.Linq;

namespace NewaccNet.Contracts.MasterData
{
    public enum SchemaStructureKind
    {
        Flat,
        Hierarchical,
        MasterDetail
    }

    public sealed class ImportFieldDefinition
    {
        public string FieldKey { get; }
        public string TechnicalTag { get; }
        public string DisplayLabel { get; }
        public bool IsRequired { get; }
        public bool IsPrimaryKey { get; }
        public int? MaxLength { get; }
        public IReadOnlyList<string> Aliases { get; }
        public string? HelpText { get; }

        public ImportFieldDefinition(
            string fieldKey,
            string displayLabel,
            bool isRequired = false,
            bool isPrimaryKey = false,
            int? maxLength = null,
            IEnumerable<string>? aliases = null,
            string? helpText = null)
        {
            FieldKey = fieldKey ?? throw new ArgumentNullException(nameof(fieldKey));
            TechnicalTag = $"[{fieldKey}]";
            DisplayLabel = displayLabel ?? fieldKey;
            IsRequired = isRequired;
            IsPrimaryKey = isPrimaryKey;
            MaxLength = maxLength;
            Aliases = aliases?.ToList() ?? new List<string>();
            HelpText = helpText;
        }

        public string DropdownDisplay => $"{TechnicalTag} - {DisplayLabel}";
    }

    public interface IEntityImportSchema
    {
        string EntityName { get; }
        string DisplayName { get; }
        SchemaStructureKind StructureKind { get; }
        IReadOnlyList<ImportFieldDefinition> Fields { get; }

        ImportFieldDefinition? MatchField(string rawHeader);
    }

    public abstract class EntityImportSchemaBase : IEntityImportSchema
    {
        public abstract string EntityName { get; }
        public abstract string DisplayName { get; }
        public virtual SchemaStructureKind StructureKind => SchemaStructureKind.Flat;
        public abstract IReadOnlyList<ImportFieldDefinition> Fields { get; }

        public virtual ImportFieldDefinition? MatchField(string rawHeader)
        {
            if (string.IsNullOrWhiteSpace(rawHeader)) return null;

            var clean = rawHeader.Trim();

            // 1. Khớp chính xác TechnicalTag: [MaterialId] hoặc [Partner.Id]
            foreach (var f in Fields)
            {
                if (string.Equals(clean, f.TechnicalTag, StringComparison.OrdinalIgnoreCase))
                    return f;

                if (string.Equals(clean, f.FieldKey, StringComparison.OrdinalIgnoreCase))
                    return f;

                if (string.Equals(clean, $"[{EntityName}.{f.FieldKey}]", StringComparison.OrdinalIgnoreCase))
                    return f;
            }

            // 2. Chuẩn hóa chuỗi để khớp với nhãn hiển thị hoặc Alias
            var norm = clean.ToLowerInvariant();
            norm = norm.Replace("[", "").Replace("]", "").Replace("(*)", "").Trim();

            // 2.1 Khớp nhãn hiển thị
            foreach (var f in Fields)
            {
                var labelNorm = f.DisplayLabel.ToLowerInvariant().Replace("(*)", "").Trim();
                if (norm == labelNorm) return f;
            }

            // 2.2 Khớp với danh sách bí danh (Aliases)
            // Ưu tiên 1: Khớp chính xác hoàn toàn (Exact match), sắp xếp alias dài trước cụm từ ngắn
            var allAliases = Fields.SelectMany(f => f.Aliases.Select(a => new { Field = f, Alias = a.ToLowerInvariant().Trim() }))
                                   .OrderByDescending(x => x.Alias.Length)
                                   .ToList();

            foreach (var item in allAliases)
            {
                if (norm == item.Alias)
                {
                    return item.Field;
                }
            }

            // Ưu tiên 2: Khớp theo ranh giới từ (Word Boundary), KHÔNG dùng Contains để tránh "hotel" khớp "tel"
            foreach (var item in allAliases)
            {
                if (item.Alias.Length >= 3 &&
                    (norm.StartsWith(item.Alias + " ") || norm.EndsWith(" " + item.Alias) || norm.Contains(" " + item.Alias + " ")))
                {
                    return item.Field;
                }
            }

            return null;
        }
    }

    /// <summary>
    /// Lược đồ nhập danh mục Đối tác / Đối tượng công nợ (Partner)
    /// </summary>
    public sealed class PartnerImportSchema : EntityImportSchemaBase
    {
        public override string EntityName => "Partner";
        public override string DisplayName => "Đối tác - Đối tượng Công nợ";

        public override IReadOnlyList<ImportFieldDefinition> Fields { get; } = new List<ImportFieldDefinition>
        {
            new ImportFieldDefinition("Id", "Mã đối tác (*)", isRequired: true, isPrimaryKey: true, maxLength: 20,
                aliases: new[] { "mã", "mã đối tác", "mã đối tượng", "mã kh", "mã ncc", "mã khách hàng", "mã nhà cung cấp", "partnerid", "code" },
                helpText: "Mã định danh duy nhất của đối tác (tối đa 20 ký tự)"),

            new ImportFieldDefinition("CustomerName", "Tên đối tác (*)", isRequired: true, maxLength: 255,
                aliases: new[] { "tên", "tên đối tác", "tên đối tượng", "tên khách hàng", "tên nhà cung cấp", "tên công ty", "customername", "name" },
                helpText: "Tên đầy đủ của khách hàng/nhà cung cấp"),

            new ImportFieldDefinition("Taxno", "Mã số thuế", maxLength: 50,
                aliases: new[] { "mst", "mã số thuế", "tax", "taxno", "taxcode" },
                helpText: "Mã số thuế của doanh nghiệp"),

            new ImportFieldDefinition("Address", "Địa chỉ", maxLength: 255,
                aliases: new[] { "địa chỉ", "trụ sở", "address" },
                helpText: "Địa chỉ giao dịch hoặc đăng ký thuế"),

            new ImportFieldDefinition("Phonenumber", "Số điện thoại", maxLength: 30,
                aliases: new[] { "sđt", "điện thoại", "phone", "phonenumber", "tel" }),

            new ImportFieldDefinition("Faxnumber", "Số Fax", maxLength: 30,
                aliases: new[] { "fax", "faxnumber", "số fax" }),

            new ImportFieldDefinition("Isemployee", "Là nhân viên (True/False)",
                aliases: new[] { "nhân viên", "là nhân viên", "cán bộ", "isemployee" },
                helpText: "Đánh dấu đối tác là cán bộ nhân viên trong công ty (True/False)"),

            new ImportFieldDefinition("Note", "Ghi chú", maxLength: 500,
                aliases: new[] { "ghi chú", "note", "diễn giải" })
        };
    }

    /// <summary>
    /// Lược đồ nhập danh mục Nội dung công nợ / Loại công nợ (DebtType)
    /// </summary>
    public sealed class DebtTypeImportSchema : EntityImportSchemaBase
    {
        public override string EntityName => "DebtType";
        public override string DisplayName => "Nội dung Công nợ (Loại công nợ)";

        public override IReadOnlyList<ImportFieldDefinition> Fields { get; } = new List<ImportFieldDefinition>
        {
            new ImportFieldDefinition("Id", "Mã loại công nợ (*)", isRequired: true, isPrimaryKey: true, maxLength: 20,
                aliases: new[] { "mã", "mã loại", "mã loại công nợ", "mã nội dung", "mã loại nợ", "debttypeid", "code", "id" },
                helpText: "Mã loại công nợ / nội dung công nợ (tối đa 20 ký tự)"),

            new ImportFieldDefinition("TypeName", "Tên loại công nợ (*)", isRequired: true, maxLength: 255,
                aliases: new[] { "tên", "tên loại", "tên loại công nợ", "tên nội dung", "tên loại nợ", "nội dung công nợ", "typename", "name" },
                helpText: "Tên chi tiết loại công nợ (VD: Nợ tiền hàng, Nợ tiền vay, Tạm ứng...)")
        };
    }

    /// <summary>
    /// Lược đồ nhập danh mục Vật tư - Hàng hóa (InventoryItem)
    /// </summary>
    public sealed class InventoryItemImportSchema : EntityImportSchemaBase
    {
        public override string EntityName => "InventoryItem";
        public override string DisplayName => "Vật tư - Hàng hóa";

        public override IReadOnlyList<ImportFieldDefinition> Fields { get; } = new List<ImportFieldDefinition>
        {
            new ImportFieldDefinition("MaterialId", "Mã vật tư (*)", isRequired: true, isPrimaryKey: true, maxLength: 20,
                aliases: new[] { "mã", "mã vt", "mã vật tư", "mã hàng", "mã sp", "mã sản phẩm", "materialid", "code", "itemcode" },
                helpText: "Mã định danh duy nhất của vật tư (tối đa 20 ký tự)"),

            new ImportFieldDefinition("MaterialName", "Tên vật tư (*)", isRequired: true, maxLength: 255,
                aliases: new[] { "tên", "tên vt", "tên vật tư", "tên hàng", "tên hàng hóa", "tên sp", "tên sản phẩm", "diễn giải", "materialname", "name", "itemname" },
                helpText: "Tên chi tiết của vật tư, hàng hóa"),

            new ImportFieldDefinition("Unit", "Đơn vị tính", maxLength: 10,
                aliases: new[] { "đvt", "đơn vị", "đơn vị tính", "unit", "dvt" },
                helpText: "Đơn vị tính (Cái, Kg, Hộp, Mét...)"),

            new ImportFieldDefinition("Categoryid", "Mã nhóm", maxLength: 10,
                aliases: new[] { "nhóm", "mã nhóm", "loại vật tư", "category", "categoryid", "group" },
                helpText: "Mã nhóm vật tư hàng hóa"),

            new ImportFieldDefinition("Text1", "Quy cách / Thông số", maxLength: 255,
                aliases: new[] { "quy cách", "thông số", "model", "kích thước" }),

            new ImportFieldDefinition("Text2", "Xuất xứ / Hãng", maxLength: 255,
                aliases: new[] { "xuất xứ", "nước sx", "hãng", "nhà sản xuất", "brand" })
        };
    }

    /// <summary>
    /// Lược đồ nhập danh mục Hạng mục / Yếu tố Chi phí (CostElement)
    /// </summary>
    public sealed class CostElementImportSchema : EntityImportSchemaBase
    {
        public override string EntityName => "CostElement";
        public override string DisplayName => "Khoản mục - Yếu tố Chi phí";

        public override IReadOnlyList<ImportFieldDefinition> Fields { get; } = new List<ImportFieldDefinition>
        {
            new ImportFieldDefinition("Id", "Mã khoản mục chi phí (*)", isRequired: true, isPrimaryKey: true, maxLength: 20,
                aliases: new[] { "mã", "mã chi phí", "mã yếu tố", "mã khoản mục", "mã kmcp", "costelementid", "code", "elementid" },
                helpText: "Mã định danh của khoản mục chi phí (tối đa 20 ký tự)"),

            new ImportFieldDefinition("ElementName", "Tên khoản mục chi phí (*)", isRequired: true, maxLength: 255,
                aliases: new[] { "tên", "tên chi phí", "tên khoản mục", "tên yếu tố", "nội dung chi phí", "diễn giải", "name", "elementname" },
                helpText: "Tên chi tiết của khoản mục / yếu tố chi phí"),

            new ImportFieldDefinition("Taxflag", "Tính thuế (True/False)",
                aliases: new[] { "thuế", "có thuế", "chịu thuế", "tax", "taxflag" },
                helpText: "Chi phí có chịu thuế GTGT hay không (True/False)")
        };
    }

    /// <summary>
    /// Lược đồ nhập danh mục Đối tượng tập hợp chi phí (CostObject)
    /// </summary>
    public sealed class CostObjectImportSchema : EntityImportSchemaBase
    {
        public override string EntityName => "CostObject";
        public override string DisplayName => "Đối tượng Tập hợp Chi phí";

        public override IReadOnlyList<ImportFieldDefinition> Fields { get; } = new List<ImportFieldDefinition>
        {
            new ImportFieldDefinition("Id", "Mã đối tượng CP (*)", isRequired: true, isPrimaryKey: true, maxLength: 20,
                aliases: new[] { "mã", "mã đối tượng", "mã vụ việc", "mã công trình", "mã đơn hàng", "costobjectid", "code" },
                helpText: "Mã đối tượng tập hợp chi phí (vụ việc, công trình, sản phẩm...)"),

            new ImportFieldDefinition("ObjectName", "Tên đối tượng tập hợp CP (*)", isRequired: true, maxLength: 255,
                aliases: new[] { "tên", "tên đối tượng", "tên vụ việc", "tên công trình", "objectname", "name" },
                helpText: "Tên đối tượng tập hợp chi phí")
        };
    }

    /// <summary>
    /// Kho đăng ký trung tâm các Schema danh mục (Registry)
    /// </summary>
    public static class MasterDataSchemaRegistry
    {
        private static readonly Dictionary<string, IEntityImportSchema> _schemas = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Partner"] = new PartnerImportSchema(),
            ["DebtType"] = new DebtTypeImportSchema(),
            ["InventoryItem"] = new InventoryItemImportSchema(),
            ["CostElement"] = new CostElementImportSchema(),
            ["CostObject"] = new CostObjectImportSchema()
        };

        public static IEntityImportSchema? GetSchema(string entityName)
        {
            if (string.IsNullOrWhiteSpace(entityName)) return null;
            return _schemas.TryGetValue(entityName, out var schema) ? schema : null;
        }

        public static IEnumerable<IEntityImportSchema> GetAll() => _schemas.Values;

        public static void Register(IEntityImportSchema schema)
        {
            if (schema == null) throw new ArgumentNullException(nameof(schema));
            _schemas[schema.EntityName] = schema;
        }
    }
}
