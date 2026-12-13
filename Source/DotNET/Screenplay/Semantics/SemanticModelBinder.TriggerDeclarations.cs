// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    private sealed partial class BindingContext
    {
        readonly Dictionary<string, (SemanticApplicationTrigger Trigger, Dictionary<string, SemanticProperty> Properties)> _triggerDeclarations = new(StringComparer.Ordinal);

        ImmutableArray<SemanticApplicationTrigger> RegisterTriggerDeclarations()
        {
            var triggers = ImmutableArray.CreateBuilder<SemanticApplicationTrigger>();
            foreach (var trigger in syntax.Triggers ?? [])
            {
                var bound = BindTriggerDeclaration(trigger);
                if (!_triggerDeclarations.TryAdd(trigger.Name, (bound, bound.Properties.ToDictionary(_ => _.Name, StringComparer.Ordinal))))
                {
                    Error(DiagnosticCodes.InvalidSemanticBinding, $"Trigger '{trigger.Name}' is declared more than once.", trigger.Location);
                    continue;
                }

                triggers.Add(bound);
                UsesV6 = true;
            }

            return triggers.ToImmutable();
        }

        SemanticApplicationTrigger BindTriggerDeclaration(TriggerSyntax trigger)
        {
            if (trigger.Description is not null)
            {
                Information(DiagnosticCodes.ReportOnlySemanticSyntax, $"Trigger '{trigger.Name}' description is authoring metadata.", trigger.Location);
            }

            if (trigger.File is not null)
            {
                Information(DiagnosticCodes.ReportOnlySemanticSyntax, $"Trigger '{trigger.Name}' file reference is realization provenance.", trigger.File.Location);
            }

            var address = SemanticAddress.ForTrigger(_applicationIdentity, trigger.Name);
            var id = Resolve(address, trigger.Location);
            return new(id, trigger.Name, BindTriggerProperties(trigger, address));
        }

        ImmutableArray<SemanticProperty> BindTriggerProperties(TriggerSyntax trigger, SemanticAddress address)
        {
            var properties = ImmutableArray.CreateBuilder<SemanticProperty>();
            foreach (var data in trigger.Data)
            {
                if (data.Type is null)
                {
                    Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"Trigger '{trigger.Name}' value '{data.Name}' needs a type to be executable.", data.Location);
                    continue;
                }

                var propertyAddress = SemanticAddress.ForProperty(address, data.Name);
                properties.Add(new(Resolve(propertyAddress, data.Location), data.Name, BindTypeReference(data.Type), false));
            }

            return properties.ToImmutable();
        }
    }
}
