// Capture the TCP peer before Docker Desktop replaces it with the bridge gateway.
// Never interpret client-supplied headers. nginx consumes exactly one PROXY line.
const net = require('node:net');
const os = require('node:os');

function serve(client) {
    const upstream = net.createConnection({host: '127.0.0.1', port: 15141});
    const close = () => {
        client.destroy();
        upstream.destroy();
    };
    for (const socket of [client, upstream]) {
        socket.on('error', close);
        socket.on('close', close);
        socket.setTimeout(90000, close);
    }
    const source = client.remoteAddress;
    const dest = client.localAddress;
    upstream.write(`PROXY TCP4 ${source} ${dest} ${client.remotePort} ${client.localPort}\r\n`);
    client.pipe(upstream).pipe(client);
}

const server = net.createServer(serve);
server.on('error', err => {
    console.error('Cannot open TCP 5141:', err.message);
    process.exitCode = 1;
});
server.listen(5141, '0.0.0.0', () => {
    console.log('Shop LAN is running. Keep this window open. Ctrl+C to stop.');
    for (const iface of Object.values(os.networkInterfaces()).flat()) {
        if (iface.family === 'IPv4' && !iface.internal)
            console.log(`http://${iface.address}:5141`);
    }
});
