# syntax=docker/dockerfile:1
FROM golang:1.26 AS build
WORKDIR /src
COPY go.mod go.sum ./
RUN go mod download
COPY . .
RUN CGO_ENABLED=0 go build -trimpath -ldflags="-s -w" -o /out/game ./cmd/game

# distroless has no shell: the compose healthcheck runs `/game healthcheck`.
FROM gcr.io/distroless/static-debian12:nonroot
COPY --from=build /out/game /game
EXPOSE 8080
ENTRYPOINT ["/game"]
