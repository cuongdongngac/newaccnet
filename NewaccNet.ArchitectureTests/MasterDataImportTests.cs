using System;
using System.Collections.Generic;
using NewaccNet.Contracts.MasterData;
using Xunit;

namespace NewaccNet.ArchitectureTests
{
    public class MasterDataImportTests
    {
        [Fact]
        public void MatchField_ExactAndBoundary_ShouldNotMatch_Substrings_Like_Hotel_To_Tel()
        {
            var schema = new PartnerImportSchema();

            // "hotel" chứa "tel", nhưng không được phép khớp với Phonenumber
            var hotelMatch = schema.MatchField("hotel");
            Assert.Null(hotelMatch);

            // "mã kho" không thuộc danh mục Partner, không được phép khớp với Id chỉ vì có từ "mã"
            var warehouseMatch = schema.MatchField("mã kho");
            Assert.Null(warehouseMatch);

            // Các trường hợp hợp lệ phải nhận diện chính xác
            var exactTelMatch = schema.MatchField("tel");
            Assert.NotNull(exactTelMatch);
            Assert.Equal("Phonenumber", exactTelMatch.FieldKey);

            var phoneMatch = schema.MatchField("điện thoại");
            Assert.NotNull(phoneMatch);
            Assert.Equal("Phonenumber", phoneMatch.FieldKey);

            var partnerIdMatch = schema.MatchField("mã đối tác");
            Assert.NotNull(partnerIdMatch);
            Assert.Equal("Id", partnerIdMatch.FieldKey);

            var partnerCodeMatch = schema.MatchField("mã khách hàng");
            Assert.NotNull(partnerCodeMatch);
            Assert.Equal("Id", partnerCodeMatch.FieldKey);

            // Tag kỹ thuật trong ngoặc vuông
            var techTagMatch = schema.MatchField("[CustomerName]");
            Assert.NotNull(techTagMatch);
            Assert.Equal("CustomerName", techTagMatch.FieldKey);
        }

        [Fact]
        public void MatchField_CostObject_And_DebtType_ShouldMatch_Correctly()
        {
            var debtSchema = new DebtTypeImportSchema();
            var costObjSchema = new CostObjectImportSchema();

            Assert.Equal("Id", debtSchema.MatchField("mã loại công nợ")?.FieldKey);
            Assert.Equal("TypeName", debtSchema.MatchField("tên nội dung")?.FieldKey);

            Assert.Equal("Id", costObjSchema.MatchField("mã đối tượng")?.FieldKey);
            Assert.Equal("ObjectName", costObjSchema.MatchField("tên đối tượng chi phí")?.FieldKey);
        }
    }
}
