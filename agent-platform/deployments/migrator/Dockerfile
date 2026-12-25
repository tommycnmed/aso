FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY mvp/be/ .
RUN dotnet tool install --tool-path /tools dotnet-ef --version 9.0.0
ENV PATH="${PATH}:/tools"
RUN dotnet build Src/Presentation/AppCore.WebApi -v q \
    && for c in Master Application; do \
         dotnet ef migrations script --idempotent --no-build \
           --project Src/Infrastructure/AppCore.Infrastructure.Persistence \
           --startup-project Src/Presentation/AppCore.WebApi \
           --context ${c}DbContext --output /out/$c.sql || exit 1; \
       done

FROM postgres:16-alpine
WORKDIR /migrator
COPY --from=build /out/ schema/
COPY deployments/seed/ seed/
COPY examples/skills/bao-cao-doanh-thu-tuan/ skill/
COPY deployments/migrator/run.sh .
RUN sed -i 's/\r$//' run.sh
ENTRYPOINT ["sh", "/migrator/run.sh"]
