using System;
using System.Linq;
using NetArchTest.Rules;
using Xunit;

namespace NewaccNet.ArchitectureTests
{
    public class ArchitectureRulesTests
    {
        [Fact]
        public void Agent_ShouldNotReference_Core_Or_DataAccess()
        {
            // Rule 3.2: NewaccNet.Agent CẤM tham chiếu Core, Tools, Office, Wpf, LLBLGen, dataaccess
            var result = Types.InAssembly(typeof(NewaccNet.Agent.AgentMarker).Assembly)
                .ShouldNot()
                .HaveDependencyOnAny(
                    "NewaccNet.Core",
                    "NewaccNet.Tools",
                    "NewaccNet.Office",
                    "NewaccNet.Wpf",
                    "DataAccess"
                )
                .GetResult();

            Assert.True(result.IsSuccessful, "NewaccNet.Agent violated architecture dependency boundaries.");
        }

        [Fact]
        public void Contracts_ShouldNotReference_AnyOtherProject()
        {
            // Rule 3.2: NewaccNet.Contracts chỉ dùng BCL & System.Text.Json, CẤM tham chiếu project khác
            var result = Types.InAssembly(typeof(NewaccNet.Contracts.VoucherDraft).Assembly)
                .ShouldNot()
                .HaveDependencyOnAny(
                    "NewaccNet.Core",
                    "NewaccNet.Agent",
                    "NewaccNet.Tools",
                    "NewaccNet.Office",
                    "NewaccNet.Wpf",
                    "DataAccess"
                )
                .GetResult();

            Assert.True(result.IsSuccessful, "NewaccNet.Contracts violated dependency isolation.");
        }

        [Fact]
        public void AiPlatform_ShouldNotReference_AnyOtherProject_Except_Contracts()
        {
            // Spec v5 10.1 (1): NewaccNet.AI.Platform không phụ thuộc gì ngoài NewaccNet.Contracts + BCL
            var referencedAssemblies = typeof(NewaccNet.AI.Platform.AiService).Assembly
                .GetReferencedAssemblies()
                .Select(a => a.Name)
                .Where(name => !string.IsNullOrEmpty(name))
                .ToList();

            // Chỉ cho phép duy nhất NewaccNet.Contracts trong các assembly nội bộ
            var internalReferences = referencedAssemblies
                .Where(name => name!.StartsWith("NewaccNet") || name!.StartsWith("DataAccess"))
                .ToList();

            Assert.Single(internalReferences);
            Assert.Equal("NewaccNet.Contracts", internalReferences[0]);

            // NetArchTest kiểm tra cấm phụ thuộc vào các namespace của Core, Tools, Wpf, legacy AI, DataAccess
            var result = Types.InAssembly(typeof(NewaccNet.AI.Platform.AiService).Assembly)
                .ShouldNot()
                .HaveDependencyOnAny(
                    "NewaccNet.Core",
                    "NewaccNet.AI.Services",
                    "NewaccNet.AI.Gateway",
                    "NewaccNet.AI.Configuration",
                    "NewaccNet.AI.Tools",
                    "NewaccNet.Tools",
                    "NewaccNet.Wpf",
                    "NewaccNet.Office",
                    "NewaccNet.TaxInvoice",
                    "DataAccess",
                    "SD.LLBLGen.Pro.ORMSupportClasses"
                )
                .GetResult();

            Assert.True(result.IsSuccessful, "NewaccNet.AI.Platform violated dependency isolation rules.");
        }
    }
}
