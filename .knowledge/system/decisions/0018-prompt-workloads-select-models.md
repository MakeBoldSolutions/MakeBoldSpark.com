# ADR 0018: Prompt workloads select models

## Status

Accepted (2026-12-15). Amended 2026-12-29: Conversation also uses `gpt-6-luna`, and the overall limit is 200 a day.

## Context

Each stored prompt named its own model. Models were retired while prompts still pointed at them, and near-identical
prompts existed only to try different models. One shared chat profile served both personas and document generation.

## Decision

- A prompt declares a workload: Conversation, Interactive or Task. `OpenAI:Profiles:<workload>` supplies the model,
  reasoning effort and output limit. All three use `gpt-6-luna`. Conversation started on
  `gpt-6.1-terra`, which costs ten times as much per token.
- A prompt's own model stays blank. Administrators can pin one as an exception. No model call is made to choose a model.
- A prompt without a workload uses the general `PromptSparkChat` profile. Recipe chat and recipe generation keep their own profiles.
- The resolver holds the list of supported models and the reasoning efforts each accepts. `gpt-6.2-sol` is left out until a
  prompt is shown to need it.
- Conversation calls are limited to 20 a day (`Llm:DailyConversationLimit`), inside the overall limit of 200.
  The smaller limit keeps character chats from using up every site's requests.
- Chat sends the stored prompt as the only system message, and earlier replies as assistant messages.

## Consequences

- Changing a workload's model is a configuration change, not a prompt edit.
- The limit is site-wide, so one visitor can use up the day's character chats. Administrators' character chats and
  evaluations count too. It is held in memory, so a restart resets it and each running instance has its own.
- A pinned model does not change the workload: a Task prompt pinned to Terra is bounded only by the overall limit.
- Conversation moved to Luna for cost; persona quality on Terra compared with Luna was not measured. If personas read worse,
  set `OpenAI:Profiles:Conversation:Model` back to `gpt-6.1-terra`, or pin Terra on the prompts that need it.
