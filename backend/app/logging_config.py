import logging
import re


class RedactApiKey(logging.Filter):
    """Uvicorn WS handshake logs include query strings even with --no-access-log."""

    def filter(self, record):
        def redact(value):
            if isinstance(value, str):
                return re.sub(r"([?&]api_key=)[^&\s\"]*", r"\1[REDACTED]", value)
            return value

        record.msg = redact(record.msg)
        if isinstance(record.args, tuple):
            record.args = tuple(redact(arg) for arg in record.args)
        return True


def install():
    for name in ("uvicorn.error", "uvicorn.access"):
        logger = logging.getLogger(name)
        if not any(isinstance(f, RedactApiKey) for f in logger.filters):
            logger.addFilter(RedactApiKey())
