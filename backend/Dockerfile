FROM python:3.12.11-slim
WORKDIR /srv
COPY pyproject.toml ./
RUN python -c "import tomllib,subprocess; subprocess.check_call(['pip','install','--no-cache-dir',*tomllib.load(open('pyproject.toml','rb'))['project']['dependencies']])"
COPY app ./app
RUN pip install --no-cache-dir --no-deps . && useradd --create-home --uid 10001 garden \
    && mkdir -p /data/images && chown garden:garden /data/images
USER garden
# Exactly one worker: every worker would otherwise ingest the same MQTT messages.
CMD ["uvicorn", "app.main:app", "--host", "0.0.0.0", "--port", "8000", "--workers", "1", "--no-access-log"]
