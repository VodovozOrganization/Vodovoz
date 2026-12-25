FROM docker.vod.qsolution.ru:5100/aspnet-5-new-ssl:latest

USER root

# Корневой сертификат НУЦ Минцифры (Russian Trusted Root CA).
# Нужен для TLS-запросов к API MAX: platform-api2.max.ru.
COPY Russian_Trusted_Root_CA.cer /usr/local/share/ca-certificates/russian_trusted_root_ca.crt

RUN chmod 644 /usr/local/share/ca-certificates/russian_trusted_root_ca.crt \
    && update-ca-certificates
