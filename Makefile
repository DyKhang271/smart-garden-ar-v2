PYTHON ?= python
.PHONY: up down logs sim psql mqtt-sub make-passwd init ps test lint validate
up down logs sim psql mqtt-sub ps:
	$(PYTHON) infra/manage.py $@
make-passwd:
	$(PYTHON) infra/manage.py passwd
init:
	$(PYTHON) infra/manage.py init
test: validate
	$(PYTHON) -m unittest discover -s scripts/tests -v
	$(PYTHON) -m pytest simulator/tests -q
	$(PYTHON) -m pytest -c backend/pyproject.toml backend/tests -m "not integration" -q
	$(PYTHON) -m pytest -c model-server/pyproject.toml model-server/tests -q
lint:
	$(PYTHON) -m ruff check backend
	$(PYTHON) -m ruff check model-server
validate:
	$(PYTHON) scripts/validate_contracts.py
