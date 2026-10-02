using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using System.ComponentModel;
using System.Reflection;
using System.Text.Json.Nodes;

namespace Api.OpenApi;

internal sealed class EnumSchemaTransformer : IOpenApiSchemaTransformer
{
    public Task TransformAsync(
        OpenApiSchema schema,
        OpenApiSchemaTransformerContext context,
        CancellationToken cancellationToken
    )
    {
        // 1. Extract the type and unwrap if it is Nullable<T>
        var type = context.JsonTypeInfo?.Type;
        if (type == null)
            return Task.CompletedTask;

        // 2. Only process if it is actually an Enum
        var actualType = Nullable.GetUnderlyingType(type) ?? type;

        if (!actualType.IsEnum)
            return Task.CompletedTask;

        var enumNames = Enum.GetNames(actualType);

        var enumValues = Enum.GetValuesAsUnderlyingType(actualType).Cast<object>().ToArray();

        var namesArray = new JsonArray();
        var descriptionsArray = new JsonArray();
        var valuesList = new List<JsonNode>(enumNames.Length);

        for (int i = 0; i < enumNames.Length; i++)
        {
            var name = enumNames[i];

            namesArray.Add(JsonValue.Create(name));

            var value = JsonValue.Create(enumValues[i]);

            if (value != null)
                valuesList.Add(value);

            var field = actualType.GetField(name);

            var description =
                field?.GetCustomAttribute<DescriptionAttribute>()?.Description ?? string.Empty;

            descriptionsArray.Add(JsonValue.Create(description));
        }

        schema.Enum = valuesList;

        schema.Extensions ??= new Dictionary<string, IOpenApiExtension>();

        schema.Extensions["x-enum-varnames"] = new JsonNodeExtension(namesArray);

        if (descriptionsArray.Any(d => !string.IsNullOrEmpty(d?.ToString())))
        {
            schema.Extensions["x-enum-descriptions"] = new JsonNodeExtension(descriptionsArray);
        }

        return Task.CompletedTask;
    }
}
