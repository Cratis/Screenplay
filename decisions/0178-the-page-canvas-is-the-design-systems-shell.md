# 0178: The page canvas is the design system's Shell

- Status: accepted
- Decision: Cratis/Screenplay#1406

The renderer paints the page around and below every root template with the `default` variant of the design system's `Shell` component: `background`, `text` and `font` in the profile's mode. This holds for an own layout, an own application-scope screen template and a blueprint template. An own root template does not paint the page itself. A design system without `Shell` leaves the canvas to the theme package's ground for the scheme, with no diagnostic. The contract is documented in [The page canvas](../Documentation/screenplay/design-system.md#the-page-canvas).

The language was already correct: the design system and the theme resolve `Shell` like any component. What was missing was a statement of which component paints the page, so an author could not bind it on purpose. Scene's default design system and the blueprint shell already use `Shell`, so naming it is the smallest true choice. Component anatomy stays in the design system and values in the theme (decision 0145).

Alternatives rejected:

- **A new construct** (a page background under `appearance`, or surface lines on an application-scope screen template). It duplicates component anatomy outside the design system, while `appearance` is being narrowed to `color scheme`, and it would touch every syntax surface for no expressive gain.
- **A compiler warning** for a dark profile with an own root and no `Shell`. With the renderer fix the canvas falls back to the theme package's ground, so nothing is broken, and the warning would couple the compiler to renderer component names.
- **`Page` as the canvas component.** Only the components package reads it, while the blueprint shell reads `Shell`; one name lets one binding cover both blueprint and own roots.
- **An MCP `ui-profiles` canvas field.** It adds an output surface and can come later if agents need it.

Consequence: renderers must paint the canvas for own application-scope root templates. Today Scene composes such a root as a plain template that paints nothing; that fix is tracked in a Cratis/Scene issue, linked from #1406. Until it ships, Stage is not affected by this decision (Stage `none`) and Acme Storefront keeps its light scheme. There is no new syntax, no diagnostic and no executable-model change, because the design system is deferred UI configuration (`PLAY0269`).
