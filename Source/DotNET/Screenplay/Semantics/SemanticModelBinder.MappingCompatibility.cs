// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    private sealed partial class BindingContext
    {
        static string Article(SemanticTypeReference type) => type.IsOptional ? "an optional" : "a required";

        /// <summary>
        /// Reports a mapping whose property source cannot be assigned to its target at the mapping, with the same rule the
        /// validator enforces on the finished model, so the defect is not left to surface as a root-located contract error.
        /// </summary>
        /// <param name="mapping">The authored mapping.</param>
        /// <param name="sources">The properties a path source can name.</param>
        /// <param name="target">The target property.</param>
        /// <param name="declaration">The kind and name of the declaration the mapping assigns into, such as <c>event 'AlertRaised'</c>.</param>
        /// <param name="admitsPresence">Whether the mapping belongs to a command production, whose condition can prove an optional source present.</param>
        /// <returns><see langword="true"/> when the mapping is compatible or its source is not a property.</returns>
        bool IsCompatibleMapping(PropertyMappingSyntax mapping, Dictionary<string, SemanticProperty> sources, SemanticProperty target, string declaration, bool admitsPresence = false)
        {
            if (mapping.Source is not PathExpressionSyntax path || !sources.TryGetValue(path.Path, out var source) ||
                SemanticTypeCompatibility.IsCompatibleSource(source.Type, target.Type) ||
                SemanticTypeCompatibility.ConvertsConcept(source.Type, target.Type, id => _boundConcepts.GetValueOrDefault(id)))
            {
                return true;
            }

            var targetShape = target.Type.IsOptional ? "optional" : "required";
            var message = $"Mapping '{mapping.Property}' into {declaration} assigns {Article(source.Type)} '{DescribeType(source.Type)}' to the {targetShape} property '{target.Name}' of type '{DescribeType(target.Type)}'.";
            Error(DiagnosticCodes.InvalidSemanticBinding, $"{message} {MappingTypeFix(source.Type, target.Type, admitsPresence ? path.Path : null)}", mapping.Location);
            return false;
        }

        string MappingTypeFix(SemanticTypeReference source, SemanticTypeReference target, string? testable = null) =>
            source.IsOptional && !target.IsOptional && SemanticTypeCompatibility.IsCompatibleSource(source with { IsOptional = false }, target)
                ? $"Make the source required, make the target optional, or map a default value.{(testable is null ? string.Empty : $" To record the event only when '{testable}' is supplied, use 'produces when {testable} != null'.")}"
                : $"Map a value of type '{DescribeType(target)}' instead.";

        string InvocationTypeMismatch(string source, SemanticTypeReference sourceType, string target, SemanticTypeReference targetType) =>
            $"'{source}' has {Article(sourceType)} '{DescribeType(sourceType)}' and cannot be assigned to '{target}' of type '{DescribeType(targetType)}' ({(targetType.IsOptional ? "optional" : "required")}). {MappingTypeFix(sourceType, targetType)}";

        string DescribeType(SemanticTypeReference type) => SemanticTypeDisplay.Describe(
            type,
            id => _concepts.FirstOrDefault(entry => entry.Value.Id == id).Key,
            id => _types.FirstOrDefault(entry => entry.Value.Id == id).Key);
    }
}
