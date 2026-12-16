using SL.Domain.Entities;
using SL.Services.Services;
using Xunit;

namespace SL.Tests.Architecture
{
    public class DependencyTests
    {
        [Fact]
        public void Domain_Should_Not_Reference_Infrastructure_Services_Or_Frameworks()
        {
            var domainAssembly = typeof(Post).Assembly;
            var referenced = domainAssembly.GetReferencedAssemblies().Select(a => a.Name!).ToList();

            Assert.DoesNotContain(referenced, name => name.StartsWith("SL.Infrastructures", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(referenced, name => name.StartsWith("SL.Services", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(referenced, name => name.StartsWith("SL.WebApi", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(referenced, name => name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(referenced, name => name.StartsWith("Microsoft.AspNetCore", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(referenced, name => name.StartsWith("Swashbuckle", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(referenced, name => name.StartsWith("Microsoft.IdentityModel", StringComparison.OrdinalIgnoreCase));
        }

        [Fact]
        public void Services_Should_Not_Reference_Infrastructure_WebApi_Or_EfCore()
        {
            var servicesAssembly = typeof(PostService).Assembly;
            var referenced = servicesAssembly.GetReferencedAssemblies().Select(a => a.Name!).ToList();

            Assert.Contains("SL.Domain", referenced);
            Assert.DoesNotContain(referenced, name => name.StartsWith("SL.Infrastructures", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(referenced, name => name.StartsWith("SL.WebApi", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(referenced, name => name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(referenced, name => name.StartsWith("Microsoft.AspNetCore", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(referenced, name => name.StartsWith("System.IdentityModel.Tokens.Jwt", StringComparison.OrdinalIgnoreCase));
        }
    }
}
