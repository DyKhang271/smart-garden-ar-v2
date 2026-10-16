PYTHON ?= python
.PHONY: up down logs sim test lint validate
up down logs sim:
	@echo "TODO (Phase 02)"
test: validate
	$(PYTHON) -m unittest discover -s scripts/tests -v
lint:
	@echo "TODO (Phase 04)"
validate:
	$(PYTHON) scripts/validate_contracts.py
