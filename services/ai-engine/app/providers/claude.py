"""Claude client: one structured call per agent, validated against AgentOutput.

Logs never include the case description, the evidence text or what the model wrote: they may
hold personal data.
"""
import logging

import anthropic
import pydantic

from app.config.settings import Settings
from app.errors import EngineError, rejected, unavailable
from app.schemas.contracts import AgentOutput

logger = logging.getLogger(__name__)

# On a safety decline, the API re-runs the request on a fallback model it picks by category.
FALLBACK_BETA = "server-side-fallback-2026-07-01"


class ClaudeProvider:
    def __init__(self, settings: Settings, client: anthropic.AsyncAnthropic | None = None) -> None:
        self._settings = settings
        # One SDK retry: the backend already retries a 5xx once, and every retry re-runs agents.
        self._client = client or anthropic.AsyncAnthropic(
            timeout=settings.request_timeout_seconds,
            max_retries=1,
        )

    async def generate(self, context: str, instructions: str, agent: str) -> AgentOutput:
        """`context` is identical for every agent of a case, so it goes first and is cached."""
        try:
            response = await self._client.beta.messages.parse(
                model=self._settings.model,
                max_tokens=self._settings.max_tokens,
                betas=[FALLBACK_BETA],
                fallbacks="default",
                output_config={"effort": self._settings.effort},
                system=[{"type": "text", "text": context, "cache_control": {"type": "ephemeral"}}],
                messages=[{"role": "user", "content": instructions}],
                output_format=AgentOutput,
            )
        except anthropic.BadRequestError as error:
            # The request itself is unusable (for example, too long for the context window).
            logger.warning("Claude rejected the %s request: %s", agent, error.type)
            raise rejected("llm_rejected", "The model rejected the request") from error
        except (anthropic.AuthenticationError, anthropic.PermissionDeniedError) as error:
            logger.error("Claude credentials are missing or invalid (%s)", agent)
            raise unavailable("llm_auth", "The engine has no valid Claude credentials") from error
        except anthropic.APIStatusError as error:
            logger.error("Claude answered HTTP %s to the %s request", error.status_code, agent)
            raise unavailable("llm_unavailable", "The model is temporarily unavailable") from error
        except anthropic.APIConnectionError as error:
            logger.error("Could not reach Claude for the %s request", agent)
            raise unavailable("llm_unreachable", "The model could not be reached") from error
        except pydantic.ValidationError as error:
            logger.error("Claude's %s output does not match the schema", agent)
            raise EngineError(502, "llm_invalid_output", "The model returned an unusable answer") from error
        except TypeError as error:
            # The SDK raises a bare TypeError when no credential (key or `ant auth login`) exists.
            if "authentication" not in str(error):
                raise
            logger.error("No Claude credentials configured")
            raise unavailable("llm_auth", "The engine has no Claude credentials") from error

        return _parsed(response, agent)


def _parsed(response, agent: str) -> AgentOutput:
    if response.stop_reason == "refusal":
        logger.warning("Claude declined the %s request", agent)
        raise rejected("llm_refused", "The model declined to analyze this content")

    parsed = getattr(response, "parsed_output", None)

    if parsed is None:
        # Usually max_tokens: the JSON was cut. Retrying may succeed, so it is not final.
        logger.error("Claude returned no parseable %s output (stop_reason=%s)", agent, response.stop_reason)
        raise EngineError(502, "llm_invalid_output", "The model returned an unusable answer")

    return parsed
