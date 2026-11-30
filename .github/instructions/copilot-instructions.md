---
applyTo: "**/*"
---

# GitHub Copilot Instructions - DataBank Development Standards

## Purpose
This file defines how GitHub Copilot should generate code for DataBank IMX development teams.
All generated code must align with internal standards for quality, maintainability, security, and consistency.

## Scope
This repository is the **Tutorial Setup Utility**, a Windows desktop app (C#, .NET 10, WPF) that sets up the public DataBank IMX training tutorials. It has a WPF app (`TrainingSetup.App`), a UI-free logic library (`TrainingSetup.Core`), and NUnit tests (`TrainingSetup.Tests`). Follow the **Common Standards** section and the **C# Project Instructions** section for all code generation in this repository.

---

## Common Standards

### General Principles
- Prioritize **readability, maintainability, and clarity** over brevity.
- Follow **DataBank coding standards** at all times.
- Assume code will be **reviewed, tested, and deployed to client environments**.
- Avoid unsafe, experimental, or non-production-ready patterns.
- Do not introduce unnecessary dependencies or frameworks.
- Third-party packages **must** have licenses that allow closed-source commercial use.
- Prefer existing project patterns over introducing new architectural or library choices.

### Architecture and Design
- Prefer clear separation of concerns.
- Avoid tightly coupled designs.
- Design for reuse and extensibility.
- Keep controllers, endpoints, and entry points thin; place business logic in services or domain components.
- Match the structure and conventions already used by the repository unless the user explicitly requests a redesign.

### Error Handling and Security
- Validate all inputs.
- Avoid exposing sensitive information in exceptions, logs, API responses, or console output.
- Follow least-privilege principles.
- Do not generate insecure defaults, hardcoded secrets, or bypass validation/authentication/authorization checks.
- Exception and error messages must be clear, concise, grammatically correct, and end with a period.

### Comments and Documentation
- Write comments only when necessary.
- Use clear, concise US-English.
- Document complex logic, non-obvious decisions, and important operational behavior.
- Avoid comments that merely restate the code.

### Source Control and Workflow
- All code must be tracked in source control.
- Commit early and often.
- Use meaningful commit messages.
- Link commits to tasks, issues, bugs, or enhancements where appropriate.
- Use branches and pull requests for review; do not commit directly to protected mainline branches.

### Code Reviews and Quality Gates
- All code must be reviewed before merge or delivery.
- Address correctness, readability, performance, security, and maintainability.
- Where applicable, code must pass SonarQube or other required quality gates before merge.

### Testing and QA Expectations
- Follow a **test-driven mindset** where practical.
- Ensure new code is testable.
- Include unit tests and integration tests where appropriate.
- Consider edge cases, invalid inputs, failure scenarios, and regression risk.

### Prohibited Practices
- Do NOT generate hardcoded credentials, secrets, tokens, or connection strings.
- Do NOT introduce unapproved third-party libraries.
- Do NOT expose internal implementation details unnecessarily.
- Do NOT produce code that violates DataBank IP, security, or delivery policies.

---

## C# Project Instructions
### General Style
- Write idiomatic, readable C# for .NET 10 with nullable reference types enabled.
- Prefer explicit, maintainable code over compact or clever code.
- Match the existing layout: logic with no user interface goes in `TrainingSetup.Core`, in one folder (and namespace) per area. Keep `TrainingSetup.App` limited to windows and startup code.
- Shared version and company information lives in `Directory.Build.props`. Change the version there for a release.
### Error Handling and Logging
- Throw specific exception types instead of `Exception` where practical, and preserve the inner exception when wrapping.
- Use the repository's existing logging (`Databank.Logging` with Serilog) and exception helpers (`Databank.Exceptions`) instead of `Console` output.
- Never log or write secrets. The NuGet token and GitHub token are saved only as user environment variables, and `NuGet.Config` must refer to the token rather than contain it.
### Security
- Installs run in a second, elevated copy of the app. Keep the main window running without administrator rights, and keep the elevated work as small as possible.
- Validate data read from each tutorial's `setup.json` and from GitHub before using it.
### Testing
- Unit tests **must** use **NUnit** in `TrainingSetup.Tests`. Do not introduce other test frameworks.
- Use the existing fakes (such as `FakeProcessRunner`) instead of running real processes, installs, or network calls in tests.
- Include coverage for normal flow, validation failures, edge cases, and exception paths as appropriate.

---
## Copilot Behavior Guidelines

When generating code, Copilot should:
- Follow all applicable rules in this document automatically.
- Prefer existing project patterns over new ones.
- Match surrounding code style closely.
- Avoid speculative implementations.
- Ask for clarification through comments or generated TODO notes only when requirements are genuinely unclear.

---

## Definition of Done

Generated code is acceptable only if it:
- Runs successfully without warnings in the target project context.
- Passes required static analysis and quality gates where applicable.
- Follows the C# standards in this file.
- Includes appropriate validation, error handling, and logging.
- Is readable, maintainable, and testable.
