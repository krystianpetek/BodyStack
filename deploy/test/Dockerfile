# A stand-in for the server: Ubuntu with its own Docker, sudo and an ordinary user. Nothing in it reaches the Docker
# that runs the test.
FROM ubuntu:24.04
RUN apt-get update && apt-get install -y --no-install-recommends \
        ca-certificates curl docker-compose-v2 docker.io iproute2 jq nginx-light openssl python3 sudo \
    && rm -rf /var/lib/apt/lists/* \
    && useradd --create-home --shell /bin/bash owner \
    && echo 'owner ALL=(ALL:ALL) NOPASSWD: ALL' > /etc/sudoers.d/owner \
    && mkdir -p /snap/bin && ln -s /usr/bin/docker /snap/bin/docker
VOLUME /var/lib/docker
CMD ["dockerd", "--log-level=error"]
