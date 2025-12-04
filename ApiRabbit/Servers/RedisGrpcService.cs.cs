using Grpc.Core;
using StackExchange.Redis;
using RabbitMQ.Client;
using System.Text;
using System.Text.Json;

namespace RedisGrpcDemo;

public class RedisGrpcService : RedisService.RedisServiceBase
{
    private readonly IConnectionMultiplexer _redis;
    private readonly IConnectionFactory _rabbitMqFactory;
    private const string QueueName = "set_redis_key_queue";

    public RedisGrpcService(
        IConnectionMultiplexer redis,
        IConnectionFactory rabbitMqFactory)
    {
        _redis = redis;
        _rabbitMqFactory = rabbitMqFactory;
    }

    public override async Task<SetRedisKeyReply> SetRedisKey(SetRedisKeyRequest request, ServerCallContext context)
    {
        // Serialize key/value thành JSON để đưa vào queue
        var payload = JsonSerializer.Serialize(new { request.Key, request.Value });
        var body = Encoding.UTF8.GetBytes(payload);

        try
        {
            using var connection = _rabbitMqFactory.CreateConnection();
            using var channel = connection.CreateModel();

            channel.QueueDeclare(
                queue: QueueName,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null);

            var properties = channel.CreateBasicProperties();
            properties.Persistent = true;

            channel.BasicPublish(
                exchange: "",
                routingKey: QueueName,
                basicProperties: properties,
                body: body);

            return new SetRedisKeyReply
            {
                Success = true,
                Message = "Message published to queue successfully."
            };
        }
        catch (Exception ex)
        {
            return new SetRedisKeyReply
            {
                Success = false,
                Message = $"Error publishing message: {ex.Message}"
            };
        }
    }

    public override async Task<GetRedisKeyReply> GetRedisKey(GetRedisKeyRequest request, ServerCallContext context)
    {
        var db = _redis.GetDatabase();
        var value = await db.StringGetAsync(request.Key);

        if (value.HasValue)
        {
            return new GetRedisKeyReply
            {
                Value = value.ToString(),
                Found = true
            };
        }

        return new GetRedisKeyReply
        {
            Value = "",
            Found = false
        };
    }
}
