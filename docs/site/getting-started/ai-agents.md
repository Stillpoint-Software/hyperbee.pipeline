---
title: Use with AI Agents
description: "Give Claude Code, Copilot, Cursor, and other coding agents the rules for writing good pipelines."
parent: Getting Started
nav_order: 4
---

# Use with AI Agents

Coding agents can put a whole operation in one step, or repeat logging and retries in every step. Your agent does better when your
repository tells it how to divide the work. Choose one of these.

## Install the Skill

A skill is a set of instructions that an agent loads when it needs them. This one covers how to divide steps, when to use middleware, and the
parts of the API that agents get wrong:

```bash
npx skills add Stillpoint-Software/hyperbee.pipeline
```

The [`skills`](https://github.com/vercel-labs/skills) tool asks which agents to install it for. To install it by hand, copy
[`skills/hyperbee-pipeline`](https://github.com/Stillpoint-Software/hyperbee.pipeline/tree/main/skills/hyperbee-pipeline) into the skills
folder of your agent. For Claude Code, that is `.claude/skills` in your repository.

## Add Rules to Your Repository

Without skills, paste this into `AGENTS.md`, `CLAUDE.md`, or the instructions file that your agent reads:

```text title="AGENTS.md"
## Pipelines (Hyperbee.Pipeline)

- List the steps of a pipeline in plain words before writing it. Each line becomes a small named method.
- Put logging, timing, retries, and transactions in middleware, not in a step. Look for existing middleware and pipeline factories first.
- Read this page before writing or changing a pipeline:
  https://stillpoint-software.github.io/hyperbee.pipeline/syntax/designing-steps.md
```

An example from your own code helps too. Agents copy the examples that they see, so choose one with several named steps.

## Read the Docs from an Agent

- **Copy page**, at the top of each page, copies it as Markdown. The menu beside it opens the page in Claude or ChatGPT.
- Every page is also available as Markdown: replace `.html` in its address with `.md`.
- [`llms.txt`](https://stillpoint-software.github.io/hyperbee.pipeline/llms.txt) summarizes the library and lists every page.

## Next

[Designing Steps](../syntax/designing-steps.html) explains the rules, with an example.
