FROM python:3.12.11-slim
WORKDIR /srv
COPY pyproject.toml ./
RUN python -c "import tomllib,subprocess; subprocess.check_call(['pip','install','--no-cache-dir',*tomllib.load(open('pyproject.toml','rb'))['project']['dependencies']])"
COPY app ./app
RUN useradd --create-home --uid 10002 garden-model
USER garden-model
CMD ["uvicorn", "app.main:app", "--host", "0.0.0.0", "--port", "8001", "--workers", "1", "--no-access-log"]
