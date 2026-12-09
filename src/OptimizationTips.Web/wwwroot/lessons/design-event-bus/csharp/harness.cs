// The harness builds a queue of messages from checkout, payments and the warehouses, and hands
// them to your OrderService. It's identical for every level. Setup is not timed; Execute is.

public enum MessageKind : byte { OrderPlaced, PaymentCaptured, OrderShipped, OrderCancelled }

// One message from the queue. The order service turns each one into domain events.
public readonly record struct Message(MessageKind Kind, int OrderId, int CustomerId, int Sku, int Quantity, long AmountCents, int Warehouse);

// Domain events: small immutable structs. Every event belongs to an order.
public interface IDomainEvent
{
    int OrderId { get; }
}

public readonly record struct OrderPlaced(int OrderId, int CustomerId, long AmountCents) : IDomainEvent;
public readonly record struct StockReserved(int OrderId, int Sku, int Quantity) : IDomainEvent;
public readonly record struct PaymentCaptured(int OrderId, long AmountCents) : IDomainEvent;
public readonly record struct OrderShipped(int OrderId, int Warehouse) : IDomainEvent;
public readonly record struct OrderCancelled(int OrderId, long RefundCents) : IDomainEvent;
public readonly record struct StockReleased(int OrderId, int Sku, int Quantity) : IDomainEvent;

public sealed record Input(Message[] Messages);

// What the subscribers worked out, read back after the queue is drained.
public sealed record Report(
    long RevenueCents, long CapturedCents, long RefundedCents,
    int AwaitingShipment, int Shipped, long UnitsReserved,
    int RepeatCustomers, long LoyaltyPoints, int FlaggedOrders, int TopSkuUnits,
    int LedgerEntries, int BusiestWarehouse, int SkusToReindex,
    int EmailsQueued, int WebhooksQueued, int AuditedEvents, long AuditChecksum);

public static class Shop
{
    public const int Skus = 5_000;
    public const int Customers = 10_000;
    public const int Warehouses = 6;
}

public static class Harness
{
    // size = number of messages in the queue.
    public static Input Setup(int size)
    {
        var random = new Random(42);
        var messages = new Message[size];
        var open = new List<(int OrderId, int Customer, int Sku, int Qty, long Amount, bool Paid)>();
        int nextOrder = 1;
        for (int i = 0; i < size; i++)
        {
            int roll = random.Next(100);
            if (open.Count < 50 || roll < 40)
            {
                var order = (nextOrder++, random.Next(Shop.Customers), random.Next(Shop.Skus), random.Next(1, 5), (long)random.Next(500, 40_000), false);
                open.Add(order);
                messages[i] = new Message(MessageKind.OrderPlaced, order.Item1, order.Item2, order.Item3, order.Item4, order.Item5, 0);
                continue;
            }
            int pick = random.Next(open.Count);
            var o = open[pick];
            if (!o.Paid && roll < 90)
            {
                open[pick] = o with { Paid = true };
                messages[i] = new Message(MessageKind.PaymentCaptured, o.OrderId, o.Customer, o.Sku, o.Qty, o.Amount, 0);
            }
            else
            {
                open[pick] = open[^1];
                open.RemoveAt(open.Count - 1);
                messages[i] = o.Paid && roll < 97
                    ? new Message(MessageKind.OrderShipped, o.OrderId, o.Customer, o.Sku, o.Qty, o.Amount, random.Next(Shop.Warehouses))
                    : new Message(MessageKind.OrderCancelled, o.OrderId, o.Customer, o.Sku, o.Qty, o.Paid ? o.Amount : 0, 0);
            }
        }
        return new Input(messages);
    }

    public static Report Execute(Input input) => OrderService.Run(input.Messages);

    public static string Describe(Report r) =>
        $"revenue {r.RevenueCents / 100m:F2}, captured {r.CapturedCents / 100m:F2}, refunded {r.RefundedCents / 100m:F2}, " +
        $"awaiting shipment {r.AwaitingShipment}, shipped {r.Shipped}, units reserved {r.UnitsReserved}, " +
        $"repeat customers {r.RepeatCustomers}, loyalty points {r.LoyaltyPoints}, flagged {r.FlaggedOrders}, top SKU units {r.TopSkuUnits}, " +
        $"ledger entries {r.LedgerEntries}, busiest warehouse {r.BusiestWarehouse}, SKUs to reindex {r.SkusToReindex}, " +
        $"emails {r.EmailsQueued}, webhooks {r.WebhooksQueued}, audited {r.AuditedEvents}, audit checksum {r.AuditChecksum}";
}
