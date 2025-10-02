namespace userService.Services
{
    using RabbitMQ.Client;
    using RabbitMQ.Client.Events;
    using System;
    using System.Text;

    public class RabbitMqListenerService
    {
        private readonly IConnection _connection;
        private readonly IChannel _channel;

        public RabbitMqListenerService(IConnection connection, IChannel channel)
        {
            _connection = connection;
            _channel = channel;
        }

        public void StartListening()
        {
            _channel.QueueDeclareAsync("userQueue", durable: false, exclusive: false, autoDelete: false, arguments: null);

            var consumer = new AsyncEventingBasicConsumer(_channel);
            consumer.ReceivedAsync += async (model, ea) =>
            {
                var body = ea.Body.ToArray();
                var message = Encoding.UTF8.GetString(body);
                Console.WriteLine($"Ontvangen bericht: {message}");

                // Voeg hier je logica toe om het bericht asynchroon te verwerken
            };

            _channel.BasicConsumeAsync(queue: "userQueue", autoAck: true, consumer: consumer);
            Console.WriteLine("Luister naar berichten op de queue 'userQueue'.");
        }
    }

}
