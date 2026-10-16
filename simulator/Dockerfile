FROM python:3.12.11-slim
WORKDIR /app
COPY requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt && useradd --uid 10001 --create-home simulator
COPY sim.py device.py scenarios.py pump.py ./
USER simulator
ENTRYPOINT ["python", "-u", "sim.py"]
