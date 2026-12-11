"""Engine settings, read once from environment variables (see the root .env.example).

The Anthropic SDK reads ANTHROPIC_API_KEY (or an `ant auth login` profile) by itself, so the key
never passes through this module.
"""
import os
from dataclasses import dataclass
from functools import lru_cache


@dataclass(frozen=True)
class Settings:
    model: str
    effort: str
    max_tokens: int
    request_timeout_seconds: float
    max_input_chars: int


def _env(name: str, default: str) -> str:
    # An empty variable in .env (LLM_MODEL=) means "use the default", not "use an empty string".
    return os.getenv(name) or default


@lru_cache
def get_settings() -> Settings:
    return Settings(
        model=_env("LLM_MODEL", "claude-opus-5-5"),
        # low | medium | high | xhigh | max. Higher is more thorough and slower; the backend waits
        # at most 600 s for the whole case workflow.
        effort=_env("LLM_EFFORT", "medium"),
        max_tokens=int(_env("LLM_MAX_TOKENS", "16000")),
        request_timeout_seconds=float(_env("LLM_TIMEOUT_SECONDS", "240")),
        # Rough guard against requests that cannot fit the model's context (~4 chars per token).
        max_input_chars=int(_env("MAX_INPUT_CHARS", "2400000")),
    )
