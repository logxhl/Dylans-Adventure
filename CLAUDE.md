# CLAUDE.md

This file provides guidance to Claude Code when working with this repository.

## Shared Project Instructions

@AGENTS.md

## Claude-Specific Notes

- **Single Source of Truth:** All shared project architecture, Unity 6 conventions, tags/layers, and gotchas live in `AGENTS.md` (which is also automatically loaded by Antigravity). Update `AGENTS.md`—not this file—whenever project structure, scripts, scenes, tags, layers, or rules change so both tools stay in sync.
- **Unity Editor Workflow:** This repository has no standalone `dotnet build` pipeline without Unity-generated `.csproj` files. After editing C# scripts under `Assets/_Scripts/`, carefully verify syntax, namespaces/usings, Unity 6 APIs (`linearVelocity`, `FindFirstObjectByType`), and `[SerializeField]` compatibility, then note any Unity Inspector or Play Mode verification steps needed.
- **Keep Changes Scoped:** Avoid hand-editing `.unity` scene or `.prefab` YAML unless strictly necessary and verified; if a feature requires Inspector wiring (e.g., assigning a prefab, layer, tag, or UI reference), list the exact Inspector steps clearly in your response.
