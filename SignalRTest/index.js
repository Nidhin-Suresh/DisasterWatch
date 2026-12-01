
const signalR = require("@microsoft/signalr");

const connection = new signalR.HubConnectionBuilder()
    .withUrl("http://localhost:5273/hubs/notifications")
    .withAutomaticReconnect()
    .build();

// Listen for alerts sent by the backend.
connection.on("ReceiveAlert", (alert) => {
    console.log("\n NEW DISASTER ALERT RECEIVED!");
    console.log(alert);
});

async function startConnection() {
    try {
        await connection.start();

        console.log("SignalR connected successfully!");
        console.log("Connection ID:", connection.connectionId);
        console.log("Waiting for disaster alerts...");
    } catch (error) {
        console.error("SignalR connection failed:", error);
        setTimeout(startConnection, 5000);
    }
}

startConnection();
