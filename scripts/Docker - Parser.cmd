cd ..

docker compose --profile tools build parser
docker compose up -d --wait db
docker compose run --rm parser
PAUSE
