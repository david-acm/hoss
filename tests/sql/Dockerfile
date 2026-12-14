# The SQL Server 2025 image of every test host (Testcontainers in Hoss.WebTests and Hoss.E2eTests, through
# tests/sql/SqlServerImage.cs), of tests/scripts/smoke-api.test.sh, CI's pre-pull and docker-compose.yml (which builds
# this file): written once, here. Pinned by digest so a new 2025-latest never changes a test run unannounced;
# Dependabot (docker, /tests/sql) opens a PR when the tag moves. The tag stays for humans: 2025-latest.
FROM mcr.microsoft.com/mssql/server:2025-latest@sha256:aae5822b8217fb1d232c961528e30bdde30e08bc486995d90448b437db830450
