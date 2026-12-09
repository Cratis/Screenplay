# Projection text templates, ESM v68

`source/module.play` shows ordered text and scalar holes, `set once`, a literal-only template, source identity, occurrence time, and a caller member. `FullName` checks both a rewritten value and a value kept by `set once`. `EmptyName` checks that an empty optional name contributes no characters. The .NET replay specs also cover an explicit null optional value; source specifications cannot author a null in an event assertion.

Load the source and frozen expected bytes from `ProjectionTemplatesCorpus.V68`. Use the included identity catalog when compiling so declarations reconcile to their recorded IDs. Run the embedded specifications and compare ESM bytes and revision. Consumers that cannot evaluate the templates must refuse the model rather than skip the mappings. See [decision 0183](../../../../../../decisions/0183-projection-text-templates-esm-v68.md) for Chronicle lowering.
