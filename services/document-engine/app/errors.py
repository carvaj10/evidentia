"""Engine failures and the HTTP status each one maps to.

Matches the contract in packages/contracts/extraction.schema.json and the backend client
(DocumentEngineClient.cs):
- 400, 413, 415, 422: permanent failure on this file (backend marks evidence failed without retry).
- 5xx: transient failure (backend retries via Polly).
"""
from __future__ import annotations


class ExtractionError(Exception):
    def __init__(self, status_code: int, code: str, message: str) -> None:
        super().__init__(message)
        self.status_code = status_code
        self.code = code
        self.message = message


def bad_request(code: str, message: str) -> ExtractionError:
    return ExtractionError(400, code, message)


def too_large(message: str) -> ExtractionError:
    return ExtractionError(413, "file_too_large", message)


def unsupported_media_type(message: str) -> ExtractionError:
    return ExtractionError(415, "unsupported_media_type", message)


def unprocessable(code: str, message: str) -> ExtractionError:
    return ExtractionError(422, code, message)


def unavailable(code: str, message: str) -> ExtractionError:
    return ExtractionError(503, code, message)
