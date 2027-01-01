# Hyperbee Pipeline docs site

Renders the Markdown in `docs/site` with [Starlight](https://starlight.astro.build/).
Edit pages there. This folder holds only the theme and build setup.

## Run it locally

Requires Node 22.23.4 or later.

```bash
cd docs/starlight
npm ci
npm run dev
```

Open http://localhost:4321/hyperbee.pipeline/. Pages reload as you edit.
Restart the server after changing `title`, `parent`, or `nav_order`, because the sidebar is built at startup.

Search works only in a production build:

```bash
npm run build
npm run preview
```

## Add a page

Add a Markdown file under `docs/site` with this front matter:

```yaml
---
title: My Page
description: One sentence that says what the page answers.
parent: Middleware   # optional: the title of the parent page
nav_order: 5
---
```

The build fails if `title` or `description` is missing.

Put a child page in the folder of its section, such as `docs/site/middleware/hooks.md`, and add it to `docs/site/docs.projitems`.
The parent page stays at the top level, such as `docs/site/middleware.md`, and appears first in its section as "Overview".

## AI and search discovery

The agent skill is in `skills/hyperbee-pipeline`. Update it with `docs/site/syntax/designing-steps.md`, so that they agree.

`llms.txt` is generated on every build from `docs/site/llms-intro.txt` and each page's title and description.
Edit `llms-intro.txt` when the install steps, main API, or guidance on when to use the library changes.

Pushing to `main` publishes the site through `.github/workflows/deploy-gh-pages.yml`.

## Dependency overrides

`package.json` overrides two dependencies of `svgo`, which Astro installs: `css-select` and `css-what`.
The versions that `svgo` 4.1.0 asks for have known vulnerabilities, and no newer `svgo` release fixes them.
Remove the `overrides` block once `svgo` asks for `css-select` 7 and `css-what` 8.1 or later itself.
