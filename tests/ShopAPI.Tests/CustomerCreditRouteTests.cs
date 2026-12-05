using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using ShopAPI.Controllers;
using ShopAPI.DTOs;

namespace ShopAPI.Tests;

public sealed class CustomerCreditRouteTests
{
    [Fact]
    public async Task MyCreditRouteIsMappedAndRequiresCustomerAuthentication()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services
            .AddControllers()
            .AddApplicationPart(typeof(CustomersController).Assembly);

        await using var app = builder.Build();
        app.MapControllers();

        var endpoint = Assert.Single(
            ((IEndpointRouteBuilder)app).DataSources
                .SelectMany(source => source.Endpoints)
                .OfType<RouteEndpoint>()
                .Where(route => route.RoutePattern.RawText == "api/customers/me/credit"));

        Assert.Contains(
            "GET",
            endpoint.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods);
        Assert.Contains(
            endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>(),
            authorization => authorization.Roles == "User");

        var responses = endpoint.Metadata.GetOrderedMetadata<ProducesResponseTypeAttribute>();
        Assert.Contains(
            responses,
            response =>
                response.StatusCode == StatusCodes.Status200OK &&
                response.Type == typeof(CustomerCreditResponseDto));
        Assert.DoesNotContain(
            responses,
            response => response.StatusCode == StatusCodes.Status404NotFound);
    }
}
