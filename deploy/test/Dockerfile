# A stand-in for the server: Ubuntu with systemd, its own Docker, sudo and an ordinary user. Nothing in it reaches the
# Docker that runs the test.
FROM ubuntu:24.04
RUN apt-get update && apt-get install -y --no-install-recommends \
        ca-certificates curl dbus docker-compose-v2 docker.io iproute2 jq nftables nginx-light openssl python3 rsyslog sudo \
        systemd-sysv \
    && rm -rf /var/lib/apt/lists/* \
    && systemctl disable nginx && systemctl enable docker \
    && useradd --create-home --shell /bin/bash owner \
    && echo 'owner ALL=(ALL:ALL) NOPASSWD: ALL' > /etc/sudoers.d/owner \
    && mkdir -p /snap/bin && ln -s /usr/bin/docker /snap/bin/docker
VOLUME /var/lib/docker /var/lib/containerd
STOPSIGNAL SIGRTMIN+3
CMD ["/sbin/init"]
