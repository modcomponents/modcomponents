# Theming

`mod-datagrid.css` is plain CSS. Every class starts with `mod-`, every custom property with `--mod-`, and all rules are inside the cascade layers `mod.tokens` and `mod.components`, declared in that order. An app's own unlayered CSS beats both, and an app that uses layers decides where `mod` goes in its order.

Tokens come in two levels. An app overrides at whichever it needs, on `:root`, on a wrapper element, or on the grid itself.

## Suite tokens

Shared by every ModComponents component. The defaults are Fluent 2 `webLightTheme` and `webDarkTheme` values.

| Token | Light | Dark |
| --- | --- | --- |
| `--mod-color-accent` | `#0f6cbd` | `#479ef5` |
| `--mod-color-surface` | `#ffffff` | `#292929` |
| `--mod-color-surface-raised` | `#fafafa` | `#1f1f1f` |
| `--mod-color-text` | `#242424` | `#ffffff` |
| `--mod-color-text-muted` | `#616161` | `#adadad` |
| `--mod-color-border` | `#e0e0e0` | `#525252` |
| `--mod-color-danger` | `#b10e1c` | `#dc626d` |

Not themed by color: `--mod-radius` (4px), `--mod-font-family`, `--mod-space-2`, `--mod-focus-ring-offset`, `--mod-motion-duration` (120ms), `--mod-motion-easing`.

Two tokens are built from the ones above on the grid itself, so a wrapper's theme reaches them. Set them only to replace the built value: `--mod-color-accent-tint` (accent at 12% over the surface) and `--mod-focus-ring` (`2px solid` accent).

## Grid tokens

Each defaults to a suite token.

| Token | Default |
| --- | --- |
| `--mod-grid-height` | `30rem`. Use `100%` to fill the parent |
| `--mod-grid-row-height` | The density value: 1.75, 2 or 2.5 rem (28, 32 or 40 px at the default text size). Never below 44 px on a touch screen |
| `--mod-grid-font-size` | `0.875rem` |
| `--mod-grid-header-bg` | The raised surface |
| `--mod-grid-header-weight` | `600` |
| `--mod-grid-cell-padding-x` | `0.75rem`, or 0.5 and 1 rem for compact and comfortable |
| `--mod-grid-row-border` | `1px`. The separator is a pseudo-element, so it can be thinner on high-density screens |
| `--mod-grid-row-border-inset` | `0px`. Inset the separator from the left |
| `--mod-grid-row-hover-bg` | 4% of the text color |
| `--mod-grid-row-selected-bg` | The accent tint |
| `--mod-grid-row-selected-hover-bg` | Accent at 20% over the surface |
| `--mod-grid-row-selected-text` | The text color |
| `--mod-grid-row-selected-bar` | `2px`. Selection never relies on color alone |
| `--mod-grid-frame-radius` | `--mod-radius` |
| `--mod-grid-sort-icon-dim` | `0.45`, the opacity of the sort icon on an unsorted column |
| `--mod-grid-sort-order-color` | The header text color, for the 1, 2, ... shown when several columns are sorted |
| `--mod-grid-state-color` | The muted text color, for the empty and failed messages |
| `--mod-grid-state-padding` | `1.5rem` |
| `--mod-grid-progress-color` | The accent, for the loading bar |
| `--mod-grid-progress-height` | `2px` |

The active cell and the Try again button use `--mod-focus-ring` (built from the accent) and `--mod-focus-ring-offset`.

## Light, dark, high contrast

Light and dark follow `prefers-color-scheme`. `data-mod-theme="light"` or `"dark"` on any ancestor overrides it, so an app can offer its own switch. A theme is a block of token values:

```css
@layer mod.tokens {
  [data-mod-theme="contoso"] {
    --mod-color-accent: #8a2be2;
    --mod-color-surface: #fffdf8;
    --mod-radius: 2px;
  }
}
```

High contrast needs no theme. Under `forced-colors: active` every token maps to a system color and the selected row gets an outline. Under `prefers-reduced-motion` the motion duration is zero and the loading bar stands still.

## Sort icon

`SortIcon="GridSortIconStyle.Chevron"` swaps arrows for chevrons. Both icon sets ship inline, and a data attribute on the grid root picks one.

## Tailwind

The grid uses no Tailwind and sets the properties it needs on its own elements, so Tailwind's preflight does not change it. Map your Tailwind theme variables onto the tokens in your own CSS, with fallbacks:

```css
:root { --mod-color-accent: var(--color-blue-600, #0f6cbd); }
```
