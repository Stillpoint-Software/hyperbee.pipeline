import type { APIRoute, GetStaticPaths } from 'astro';
import { readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { readPages } from '../../sidebar.mjs';

// Serves the Markdown of every page beside its HTML, such as syntax.md for syntax.html.
// The "Copy page" button and AI tools read it. Links between pages lead to the Markdown too.
const content = resolve('../site');

export const getStaticPaths = (() =>
  readPages(content).map(({ slug, file }) => ({ params: { slug }, props: { file } }))) satisfies GetStaticPaths;

export const GET: APIRoute = ({ params, props, site }) => {
  const root = new URL(`${import.meta.env.BASE_URL.replace(/\/$/, '')}/`, site);
  const page = new URL(`${params.slug}.html`, root);
  const body = readFileSync(join(content, props.file), 'utf8')
    .replace(/^\uFEFF?---\r?\n[\s\S]*?\r?\n---\r?\n/, '')
    .replace(/\]\((?!https?:)([^)\s#]+)\.html(#[^)\s]*)?\)/g, (_, path, hash = '') => `](${new URL(`${path}.md`, page)}${hash})`)
    .trim();

  return new Response(`Source: ${page}\nAll pages: ${new URL('llms.txt', root)}\n\n${body}\n`, {
    headers: { 'Content-Type': 'text/markdown; charset=utf-8' },
  });
};
