import logging


class RedactApiKey(logging.Filter):
    """Omit every query, including encoded/duplicate params, from Uvicorn logs."""

    def filter(self, record):
        try:
            message = record.getMessage()
        except Exception:
            # A malformed format string/argument must not expose its raw input.
            message = "[unformattable log record omitted]"
        # No URL decoding or secret-name matching: auth may decode percent escapes
        # and select the last duplicate. The entire suffix is private regardless.
        if "?" in message:
            message = message.split("?", 1)[0] + "?[REDACTED]"
        record.msg, record.args = message, ()
        return True


def install():
    for name in ("uvicorn.error", "uvicorn.access"):
        logger = logging.getLogger(name)
        if not any(isinstance(f, RedactApiKey) for f in logger.filters):
            logger.addFilter(RedactApiKey())
