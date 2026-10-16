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
lint:
	@echo "TODO (Phase 04)"
validate:
	$(PYTHON) scripts/validate_contracts.py
