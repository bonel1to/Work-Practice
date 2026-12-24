# Only the host-side relay sends PROXY v1, over a loopback-only port.
listen 8082 proxy_protocol;
set_real_ip_from 172.29.114.1;
real_ip_header proxy_protocol;
