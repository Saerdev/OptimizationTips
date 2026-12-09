// Each subscriber owns one concern and knows nothing about the others. Adding a feature that
// reacts to orders means adding a class here, without touching the code that publishes.

public sealed class RevenueStats
{
    public long RevenueCents, CapturedCents, RefundedCents;

    [Subscribe] public void On(OrderPlaced e) => RevenueCents += e.AmountCents;
    [Subscribe] public void On(PaymentCaptured e) => CapturedCents += e.AmountCents;
    [Subscribe] public void On(OrderCancelled e) => RefundedCents += e.RefundCents;
}

public sealed class Inventory
{
    readonly int[] reservedBySku = new int[Shop.Skus];
    public long UnitsReserved;

    [Subscribe] public void On(StockReserved e) { reservedBySku[e.Sku] += e.Quantity; UnitsReserved += e.Quantity; }
    [Subscribe] public void On(StockReleased e) { reservedBySku[e.Sku] -= e.Quantity; UnitsReserved -= e.Quantity; }
}

public sealed class BestSellers
{
    public readonly int[] UnitsBySku = new int[Shop.Skus];

    [Subscribe] public void On(StockReserved e) => UnitsBySku[e.Sku] += e.Quantity;
    [Subscribe] public void On(StockReleased e) => UnitsBySku[e.Sku] -= e.Quantity;
}

public sealed class Fulfilment
{
    public int AwaitingShipment, Shipped;

    [Subscribe] public void On(PaymentCaptured e) => AwaitingShipment++;
    [Subscribe] public void On(OrderShipped e) { AwaitingShipment--; Shipped++; }
    [Subscribe] public void On(OrderCancelled e) { if (e.RefundCents > 0) AwaitingShipment--; } // it had been paid
}

public sealed class CustomerStats
{
    readonly int[] ordersByCustomer = new int[Shop.Customers];
    public int RepeatCustomers;

    [Subscribe] public void On(OrderPlaced e) { if (++ordersByCustomer[e.CustomerId] == 2) RepeatCustomers++; }
}

public sealed class LoyaltyProgram
{
    readonly long[] pointsByCustomer = new long[Shop.Customers];
    public long PointsAwarded;

    [Subscribe] public void On(OrderPlaced e) { long points = e.AmountCents / 100; pointsByCustomer[e.CustomerId] += points; PointsAwarded += points; }
}

public sealed class FraudMonitor
{
    public int Flagged;

    [Subscribe] public void On(OrderPlaced e) { if (e.AmountCents > 35_000) Flagged++; }
    [Subscribe] public void On(OrderCancelled e) { if (e.RefundCents > 35_000) Flagged++; }
}

public sealed class Ledger
{
    public int Entries; // accounting: one entry per payment and per refund

    [Subscribe] public void On(PaymentCaptured e) => Entries++;
    [Subscribe] public void On(OrderCancelled e) { if (e.RefundCents > 0) Entries++; }
}

public sealed class WarehouseLoad
{
    public readonly int[] ShipmentsByWarehouse = new int[Shop.Warehouses];

    [Subscribe] public void On(OrderShipped e) => ShipmentsByWarehouse[e.Warehouse]++;
}

// The storefront search shows stock levels, so a product whose stock moved needs reindexing.
public sealed class SearchIndexer
{
    readonly bool[] dirty = new bool[Shop.Skus];
    public int SkusToReindex;

    [Subscribe] public void On(StockReserved e) => MarkDirty(e.Sku);
    [Subscribe] public void On(StockReleased e) => MarkDirty(e.Sku);

    void MarkDirty(int sku) { if (!dirty[sku]) { dirty[sku] = true; SkusToReindex++; } }
}

public sealed class Notifications
{
    public int EmailsQueued; // confirmation, receipt, shipping and cancellation emails

    [Subscribe] public void On(OrderPlaced e) => EmailsQueued++;
    [Subscribe] public void On(PaymentCaptured e) => EmailsQueued++;
    [Subscribe] public void On(OrderShipped e) => EmailsQueued++;
    [Subscribe] public void On(OrderCancelled e) => EmailsQueued++;
}

// These two subscribe to the interface, so they see every event, including ones added next year.
public sealed class WebhookOutbox
{
    public int Queued; // partners get a webhook for every order event

    [Subscribe] public void On(IDomainEvent e) => Queued++;
}

public sealed class AuditLog
{
    public int Count;
    public long Checksum;

    [Subscribe] public void On(IDomainEvent e) { Count++; Checksum += e.OrderId * 2_654_435_761L; }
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
        foreach (var subscriber in new object[] { revenue, inventory, bestSellers, fulfilment, customers, loyalty, fraud, ledger, warehouses, search, notifications, webhooks, audit })
            bus.Register(subscriber);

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
