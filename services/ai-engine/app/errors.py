"""Engine failures and the HTTP status each one maps to.

The backend decides on the status alone: 400, 413 and 422 are final (Analyses.Rejected), any 5xx
is retried once (Analyses.AiEngineUnavailable). Pick the status by "would retrying help?".
"""


class EngineError(Exception):
    def __init__(self, status_code: int, code: str, message: str) -> None:
        super().__init__(message)
        self.status_code = status_code
        self.code = code
        self.message = message


def rejected(code: str, message: str) -> EngineError:
    return EngineError(422, code, message)


def too_large(message: str) -> EngineError:
    return EngineError(413, "request_too_large", message)


def unavailable(code: str, message: str) -> EngineError:
    return EngineError(503, code, message)
