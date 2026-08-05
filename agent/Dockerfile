FROM python:3.12-slim AS base

# Usuario sin privilegios: el agente procesa texto libre de terceros,
# es la superficie mas expuesta del sistema y no tiene por que ser root.
RUN useradd --create-home --uid 1001 argos

WORKDIR /app
ENV PYTHONDONTWRITEBYTECODE=1 PYTHONUNBUFFERED=1

COPY requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt

COPY --chown=argos:argos argos/ ./argos/
COPY --chown=argos:argos main.py ./

USER argos
EXPOSE 8000

HEALTHCHECK --interval=15s --timeout=3s --start-period=10s --retries=3 \
  CMD python -c "import httpx,sys; sys.exit(0 if httpx.get('http://localhost:8000/health').status_code==200 else 1)"

CMD ["uvicorn", "main:app", "--host", "0.0.0.0", "--port", "8000"]
