// Each subscriber owns one concern and knows nothing about the others. The handler methods are
// unchanged; the [Subscribe] attributes are gone, because the wiring is now written out below.

public sealed class RevenueStats
{
    public long RevenueCents, CapturedCents, RefundedCents;

    public void On(OrderPlaced e) => RevenueCents += e.AmountCents;
    public void On(PaymentCaptured e) => CapturedCents += e.AmountCents;
    public void On(OrderCancelled e) => RefundedCents += e.RefundCents;
}

public sealed class Inventory
{
    readonly int[] reservedBySku = new int[Shop.Skus];
    public long UnitsReserved;

    public void On(StockReserved e) { reservedBySku[e.Sku] += e.Quantity; UnitsReserved += e.Quantity; }
    public void On(StockReleased e) { reservedBySku[e.Sku] -= e.Quantity; UnitsReserved -= e.Quantity; }
}

public sealed class BestSellers
{
    public readonly int[] UnitsBySku = new int[Shop.Skus];

    public void On(StockReserved e) => UnitsBySku[e.Sku] += e.Quantity;
    public void On(StockReleased e) => UnitsBySku[e.Sku] -= e.Quantity;
}

public sealed class Fulfilment
{
    public int AwaitingShipment, Shipped;

    public void On(PaymentCaptured e) => AwaitingShipment++;
    public void On(OrderShipped e) { AwaitingShipment--; Shipped++; }
    public void On(OrderCancelled e) { if (e.RefundCents > 0) AwaitingShipment--; } // it had been paid
}

public sealed class CustomerStats
{
    readonly int[] ordersByCustomer = new int[Shop.Customers];
    public int RepeatCustomers;

    public void On(OrderPlaced e) { if (++ordersByCustomer[e.CustomerId] == 2) RepeatCustomers++; }
}

public sealed class LoyaltyProgram
{
    readonly long[] pointsByCustomer = new long[Shop.Customers];
    public long PointsAwarded;

    public void On(OrderPlaced e) { long points = e.AmountCents / 100; pointsByCustomer[e.CustomerId] += points; PointsAwarded += points; }
}

public sealed class FraudMonitor
{
    public int Flagged;

    public void On(OrderPlaced e) { if (e.AmountCents > 35_000) Flagged++; }
    public void On(OrderCancelled e) { if (e.RefundCents > 35_000) Flagged++; }
}

public sealed class Ledger
{
    public int Entries; // accounting: one entry per payment and per refund

    public void On(PaymentCaptured e) => Entries++;
    public void On(OrderCancelled e) { if (e.RefundCents > 0) Entries++; }
}

public sealed class WarehouseLoad
{
    public readonly int[] ShipmentsByWarehouse = new int[Shop.Warehouses];

    public void On(OrderShipped e) => ShipmentsByWarehouse[e.Warehouse]++;
}

// The storefront search shows stock levels, so a product whose stock moved needs reindexing.
public sealed class SearchIndexer
{
    readonly bool[] dirty = new bool[Shop.Skus];
    public int SkusToReindex;

    public void On(StockReserved e) => MarkDirty(e.Sku);
    public void On(StockReleased e) => MarkDirty(e.Sku);

    void MarkDirty(int sku) { if (!dirty[sku]) { dirty[sku] = true; SkusToReindex++; } }
}

public sealed class Notifications
{
    public int EmailsQueued; // confirmation, receipt, shipping and cancellation emails

    public void On(OrderPlaced e) => EmailsQueued++;
    public void On(PaymentCaptured e) => EmailsQueued++;
    public void On(OrderShipped e) => EmailsQueued++;
    public void On(OrderCancelled e) => EmailsQueued++;
}

// These two want every event. A generic method instead of an IDomainEvent parameter means
// e.OrderId is read from the struct itself, without boxing it, but each event type has to be
// subscribed by name (see OrderService.Run).
public sealed class WebhookOutbox
{
    public int Queued; // partners get a webhook for every order event

    public void Record<T>(T e) where T : struct, IDomainEvent => Queued++;
}

public sealed class AuditLog
{
    public int Count;
    public long Checksum;

    public void Record<T>(T e) where T : struct, IDomainEvent { Count++; Checksum += e.OrderId * 2_654_435_761L; }
}

public static class OrderService
{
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

        // "Every event" has to be spelled out now: a new event type must be added here, or the
        // webhooks and the audit log silently miss it.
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

        foreach (var m in messages)
        {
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

        return new Report(
            revenue.RevenueCents, revenue.CapturedCents, revenue.RefundedCents,
            fulfilment.AwaitingShipment, fulfilment.Shipped, inventory.UnitsReserved,
            customers.RepeatCustomers, loyalty.PointsAwarded, fraud.Flagged, bestSellers.UnitsBySku.Max(),
            ledger.Entries, warehouses.ShipmentsByWarehouse.Max(), search.SkusToReindex,
            notifications.EmailsQueued, webhooks.Queued, audit.Count, audit.Checksum);
    }
}
