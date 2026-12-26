using RestaurantAI.API.Controllers;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Common;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Infrastructure.Identity;

namespace RestaurantAI.ArchitectureTests;

public sealed class CleanArchitectureTests
{
    [Fact]
    public void Domain_ShouldNotReferenceApplicationInfrastructureOrApi()
    {
        var domainAssembly = typeof(BaseEntity).Assembly;
        var referencedNames = domainAssembly.GetReferencedAssemblies().Select(a => a.Name).ToList();

        Assert.DoesNotContain("RestaurantAI.Application", referencedNames);
        Assert.DoesNotContain("RestaurantAI.Infrastructure", referencedNames);
        Assert.DoesNotContain("RestaurantAI.API", referencedNames);
        Assert.DoesNotContain("Microsoft.EntityFrameworkCore", referencedNames);
    }

    [Fact]
    public void Application_ShouldNotReferenceInfrastructureOrApi()
    {
        var appAssembly = typeof(ITenantContext).Assembly;
        var referencedNames = appAssembly.GetReferencedAssemblies().Select(a => a.Name).ToList();

        Assert.DoesNotContain("RestaurantAI.Infrastructure", referencedNames);
        Assert.DoesNotContain("RestaurantAI.API", referencedNames);
        Assert.DoesNotContain("Microsoft.EntityFrameworkCore", referencedNames);
    }

    [Fact]
    public void Infrastructure_ShouldReferenceApplicationAndDomainOnlyNotApi()
    {
        var infraAssembly = typeof(TenantContext).Assembly;
        var referencedNames = infraAssembly.GetReferencedAssemblies().Select(a => a.Name).ToList();

        Assert.Contains("RestaurantAI.Application", referencedNames);
        Assert.Contains("RestaurantAI.Domain", referencedNames);
        Assert.DoesNotContain("RestaurantAI.API", referencedNames);
    }

    [Fact]
    public void ApiControllers_ShouldNotDependDirectlyOnDbContext()
    {
        var controllerTypes = typeof(TablesController).Assembly
            .GetTypes()
            .Where(t => !t.IsAbstract && t.Name.EndsWith("Controller", StringComparison.Ordinal));

        foreach (var controller in controllerTypes)
        {
            var ctorParams = controller.GetConstructors()
                .SelectMany(c => c.GetParameters())
                .Select(p => p.ParameterType.FullName ?? string.Empty);

            Assert.DoesNotContain(ctorParams, name => name.Contains("DbContext", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void Part2TenantDomainEntities_ShouldImplementITenantEntity()
    {
        Type[] tenantOwnedTypes =
        [
            typeof(RestaurantTable),
            typeof(Customer),
            typeof(CustomerConsent),
            typeof(CustomerVisit),
            typeof(CustomerReward),
            typeof(MenuCategory),
            typeof(MenuItem),
            typeof(MenuIngredient),
            typeof(MenuAllergen),
            typeof(MenuAvailability),
            typeof(AIConversation),
            typeof(AIMessage),
            typeof(AIUsageLog),
            typeof(Order),
            typeof(OrderItem),
            typeof(OrderStatusHistory),
            typeof(CustomerFeedback),
            typeof(ReviewInvitation),
            typeof(RestaurantKnowledge)
        ];

        Assert.All(tenantOwnedTypes, type => Assert.True(typeof(ITenantEntity).IsAssignableFrom(type)));
    }
}
