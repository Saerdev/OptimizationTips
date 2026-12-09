// Each subscriber owns one concern and knows nothing about the others. Handlers now take a batch:
// every event of their type since the last flush. Counting handlers don't even loop.

public sealed class RevenueStats
{
    public long RevenueCents, CapturedCents, RefundedCents;

    public void On(ReadOnlySpan<OrderPlaced> batch) { foreach (ref readonly var e in batch) RevenueCents += e.AmountCents; }
    public void On(ReadOnlySpan<PaymentCaptured> batch) { foreach (ref readonly var e in batch) CapturedCents += e.AmountCents; }
    public void On(ReadOnlySpan<OrderCancelled> batch) { foreach (ref readonly var e in batch) RefundedCents += e.RefundCents; }
}

public sealed class Inventory
{
    readonly int[] reservedBySku = new int[Shop.Skus];
    public long UnitsReserved;

    public void On(ReadOnlySpan<StockReserved> batch) { foreach (ref readonly var e in batch) { reservedBySku[e.Sku] += e.Quantity; UnitsReserved += e.Quantity; } }
    public void On(ReadOnlySpan<StockReleased> batch) { foreach (ref readonly var e in batch) { reservedBySku[e.Sku] -= e.Quantity; UnitsReserved -= e.Quantity; } }
}

public sealed class BestSellers
{
    public readonly int[] UnitsBySku = new int[Shop.Skus];

    public void On(ReadOnlySpan<StockReserved> batch) { foreach (ref readonly var e in batch) UnitsBySku[e.Sku] += e.Quantity; }
    public void On(ReadOnlySpan<StockReleased> batch) { foreach (ref readonly var e in batch) UnitsBySku[e.Sku] -= e.Quantity; }
}

public sealed class Fulfilment
{
    public int AwaitingShipment, Shipped;

    public void On(ReadOnlySpan<PaymentCaptured> batch) => AwaitingShipment += batch.Length;
    public void On(ReadOnlySpan<OrderShipped> batch) { AwaitingShipment -= batch.Length; Shipped += batch.Length; }
    public void On(ReadOnlySpan<OrderCancelled> batch) { foreach (ref readonly var e in batch) if (e.RefundCents > 0) AwaitingShipment--; } // it had been paid
}

public sealed class CustomerStats
{
    readonly int[] ordersByCustomer = new int[Shop.Customers];
    public int RepeatCustomers;

    public void On(ReadOnlySpan<OrderPlaced> batch) { foreach (ref readonly var e in batch) if (++ordersByCustomer[e.CustomerId] == 2) RepeatCustomers++; }
}

public sealed class LoyaltyProgram
{
    readonly long[] pointsByCustomer = new long[Shop.Customers];
    public long PointsAwarded;

    public void On(ReadOnlySpan<OrderPlaced> batch)
    {
        foreach (ref readonly var e in batch) { long points = e.AmountCents / 100; pointsByCustomer[e.CustomerId] += points; PointsAwarded += points; }
    }
}

public sealed class FraudMonitor
{
    public int Flagged;

    public void On(ReadOnlySpan<OrderPlaced> batch) { foreach (ref readonly var e in batch) if (e.AmountCents > 35_000) Flagged++; }
    public void On(ReadOnlySpan<OrderCancelled> batch) { foreach (ref readonly var e in batch) if (e.RefundCents > 35_000) Flagged++; }
}

public sealed class Ledger
{
    public int Entries; // accounting: one entry per payment and per refund

    public void On(ReadOnlySpan<PaymentCaptured> batch) => Entries += batch.Length;
    public void On(ReadOnlySpan<OrderCancelled> batch) { foreach (ref readonly var e in batch) if (e.RefundCents > 0) Entries++; }
}

public sealed class WarehouseLoad
{
    public readonly int[] ShipmentsByWarehouse = new int[Shop.Warehouses];

    public void On(ReadOnlySpan<OrderShipped> batch) { foreach (ref readonly var e in batch) ShipmentsByWarehouse[e.Warehouse]++; }
}

// The storefront search shows stock levels, so a product whose stock moved needs reindexing.
public sealed class SearchIndexer
{
    readonly bool[] dirty = new bool[Shop.Skus];
    public int SkusToReindex;

    public void On(ReadOnlySpan<StockReserved> batch) { foreach (ref readonly var e in batch) MarkDirty(e.Sku); }
    public void On(ReadOnlySpan<StockReleased> batch) { foreach (ref readonly var e in batch) MarkDirty(e.Sku); }

    void MarkDirty(int sku) { if (!dirty[sku]) { dirty[sku] = true; SkusToReindex++; } }
}

public sealed class Notifications
{
    public int EmailsQueued; // confirmation, receipt, shipping and cancellation emails

    public void On(ReadOnlySpan<OrderPlaced> batch) => EmailsQueued += batch.Length;
    public void On(ReadOnlySpan<PaymentCaptured> batch) => EmailsQueued += batch.Length;
    public void On(ReadOnlySpan<OrderShipped> batch) => EmailsQueued += batch.Length;
    public void On(ReadOnlySpan<OrderCancelled> batch) => EmailsQueued += batch.Length;
}

// These two want every event, subscribed by name for each event type (see OrderService.Run).
public sealed class WebhookOutbox
{
    public int Queued; // partners get a webhook for every order event

    public void Record<T>(ReadOnlySpan<T> batch) where T : struct, IDomainEvent => Queued += batch.Length;
}

public sealed class AuditLog
{
    public int Count;
    public long Checksum;

    public void Record<T>(ReadOnlySpan<T> batch) where T : struct, IDomainEvent
    {
        Count += batch.Length;
        foreach (ref readonly var e in batch) Checksum += e.OrderId * 2_654_435_761L;
    }
}

public static class OrderService
{
    // The queue hands the service messages in batches; events are delivered at the end of each.
    const int MessagesPerBatch = 512;

    public static Report Run(Message[] messages)
    {
        var bus = new EventBus();
        var revenue = new RevenueStats();
        var inventory = new Inventory();
        var bestSellers = new BestSellers();
        var fulfilment = new Fulfilment();
        var customers = new CustomerStats();
        var loyalty = new LoyaltyProgram();
        var fraud = new FraudMonitor();
        var ledger = new Ledger();
        var warehouses = new WarehouseLoad();
        var search = new SearchIndexer();
        var notifications = new Notifications();
        var webhooks = new WebhookOutbox();
        var audit = new AuditLog();

        // Who listens to what, written out and checked by the compiler. Handlers for one event
        // type run in the order of these lines.
        bus.Subscribe<OrderPlaced>(revenue.On);
        bus.Subscribe<PaymentCaptured>(revenue.On);
        bus.Subscribe<OrderCancelled>(revenue.On);
        bus.Subscribe<StockReserved>(inventory.On);
        bus.Subscribe<StockReleased>(inventory.On);
        bus.Subscribe<StockReserved>(bestSellers.On);
        bus.Subscribe<StockReleased>(bestSellers.On);
        bus.Subscribe<PaymentCaptured>(fulfilment.On);
        bus.Subscribe<OrderShipped>(fulfilment.On);
        bus.Subscribe<OrderCancelled>(fulfilment.On);
        bus.Subscribe<OrderPlaced>(customers.On);
        bus.Subscribe<OrderPlaced>(loyalty.On);
        bus.Subscribe<OrderPlaced>(fraud.On);
        bus.Subscribe<OrderCancelled>(fraud.On);
        bus.Subscribe<PaymentCaptured>(ledger.On);
        bus.Subscribe<OrderCancelled>(ledger.On);
        bus.Subscribe<OrderShipped>(warehouses.On);
        bus.Subscribe<StockReserved>(search.On);
        bus.Subscribe<StockReleased>(search.On);
        bus.Subscribe<OrderPlaced>(notifications.On);
        bus.Subscribe<PaymentCaptured>(notifications.On);
        bus.Subscribe<OrderShipped>(notifications.On);
        bus.Subscribe<OrderCancelled>(notifications.On);

        bus.Subscribe<OrderPlaced>(webhooks.Record);
        bus.Subscribe<StockReserved>(webhooks.Record);
        bus.Subscribe<PaymentCaptured>(webhooks.Record);
        bus.Subscribe<OrderShipped>(webhooks.Record);
        bus.Subscribe<OrderCancelled>(webhooks.Record);
        bus.Subscribe<StockReleased>(webhooks.Record);
        bus.Subscribe<OrderPlaced>(audit.Record);
        bus.Subscribe<StockReserved>(audit.Record);
        bus.Subscribe<PaymentCaptured>(audit.Record);
        bus.Subscribe<OrderShipped>(audit.Record);
        bus.Subscribe<OrderCancelled>(audit.Record);
        bus.Subscribe<StockReleased>(audit.Record);

        for (int start = 0; start < messages.Length; start += MessagesPerBatch)
        {
            int end = Math.Min(start + MessagesPerBatch, messages.Length);
            for (int i = start; i < end; i++)
            {
                ref readonly var m = ref messages[i];
                switch (m.Kind)
                {
                    case MessageKind.OrderPlaced:
                        bus.Publish(new OrderPlaced(m.OrderId, m.CustomerId, m.AmountCents));
                        bus.Publish(new StockReserved(m.OrderId, m.Sku, m.Quantity));
                        break;
                    case MessageKind.PaymentCaptured:
                        bus.Publish(new PaymentCaptured(m.OrderId, m.AmountCents));
                        break;
                    case MessageKind.OrderShipped:
                        bus.Publish(new OrderShipped(m.OrderId, m.Warehouse));
                        break;
                    case MessageKind.OrderCancelled:
                        bus.Publish(new OrderCancelled(m.OrderId, m.AmountCents));
                        bus.Publish(new StockReleased(m.OrderId, m.Sku, m.Quantity));
                        break;
                }
            }
            bus.Flush(); // end of the batch: every handler sees its events before the next one starts
        }

        return new Report(
            revenue.RevenueCents, revenue.CapturedCents, revenue.RefundedCents,
            fulfilment.AwaitingShipment, fulfilment.Shipped, inventory.UnitsReserved,
            customers.RepeatCustomers, loyalty.PointsAwarded, fraud.Flagged, bestSellers.UnitsBySku.Max(),
            ledger.Entries, warehouses.ShipmentsByWarehouse.Max(), search.SkusToReindex,
            notifications.EmailsQueued, webhooks.Queued, audit.Count, audit.Checksum);
    }
}
