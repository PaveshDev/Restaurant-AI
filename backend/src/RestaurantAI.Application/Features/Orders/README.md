# Order services

OrderService resolves an active QR table, obtains the same filtered menu as the plain menu page and creates a price snapshot. OrderRepository serializes writes per tenant in PostgreSQL. An optional client-generated UUID in Idempotency-Key protects checkout retries. All notes are highlighted for kitchen allergy checks, including notes that contain no recognizable allergy keyword.

KitchenOrderService exposes tenant-scoped tickets, table labels and status changes. FeedbackService accepts one private rating per served or completed order and records the first invitation display and click. INotificationScheduler.ScheduleReviewAsync is reserved for future reminders and currently completes without sending anything.
