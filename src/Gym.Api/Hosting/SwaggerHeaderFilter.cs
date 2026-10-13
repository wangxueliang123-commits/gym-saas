using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Gym.Api.Hosting;

public sealed class SwaggerHeaderFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        operation.Parameters ??= new List<OpenApiParameter>();
        operation.Parameters.Add(new OpenApiParameter
        {
            Name = "X-Store-Id",
            In = ParameterLocation.Header,
            Required = false,
            Description = "当前操作门店",
            Schema = new OpenApiSchema { Type = "string" }
        });
        operation.Parameters.Add(new OpenApiParameter
        {
            Name = "X-Request-Id",
            In = ParameterLocation.Header,
            Required = false,
            Description = "请求追踪 ID",
            Schema = new OpenApiSchema { Type = "string" }
        });
        if (context.ApiDescription.HttpMethod is "POST" or "PUT" or "PATCH")
        {
            operation.Parameters.Add(new OpenApiParameter
            {
                Name = "Idempotency-Key",
                In = ParameterLocation.Header,
                Required = false,
                Description = "下单、支付、退款、卡务操作必填",
                Schema = new OpenApiSchema { Type = "string" }
            });
        }
    }
}
