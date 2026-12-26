# API Documentation

## Part 6 routes

Paths below are relative to /api. Staff routes use a bearer token. Tenant identity comes from the verified session or a validated public link. Codes, phones and reasons are request-body fields.

| Access | Methods and paths |
| --- | --- |
| Owner, manager, staff | POST loyalty/lookup with phone or code, GET loyalty/settings |
| Owner, manager, staff | POST loyalty/orders/{id}/attach with customerId, POST loyalty/orders/{id}/paid with {} or customerId |
| Owner, manager, staff | POST loyalty/rewards/{id}/redeem with optional orderId and branchId, POST loyalty/customers/{id}/exchange/{item}, POST or DELETE loyalty/customers/{id}/wallet |
| Manager | POST loyalty/rewards/{id}/void with reason |
| Owner or manager | PUT loyalty/settings, PUT loyalty/catalogue, POST loyalty/customers/{id}/adjust with points and reason, POST loyalty/ledger/{id}/reverse with reason |
| Owner or manager | GET insights?from=YYYY-MM-DD&to=YYYY-MM-DD with optional csv=true. Inclusive restaurant dates, at most 366 days. |
| Owner | GET or DELETE insights/customers/{id}, GET or POST staff, PATCH staff/{id} with email and role. Use Inactive to deactivate. |
| Public | GET public/wallet/{token}, GET or POST public/refer/{token}, POST public/refer/{token}/otp, POST staff/reset, POST staff/access |
| SuperAdmin | GET platform, GET or PUT platform/{id}. Updates accept plan, sms, email, ai and suspended. |
| Operations | GET health/ready |

The order payment status can now be Paid. Notification template lists include ReferralInvitation for SMS and email. Staff roles retain their existing numeric authentication representation, which the frontend normalises on sign-in and refresh. The reset endpoint returns 202 for both known and unknown addresses.

OpenAPI / Swagger specifications and endpoint contracts for `RestaurantAI.API` will be maintained in this directory alongside versioned REST and SignalR hub contracts.

## Table ordering

POST /api/public/scan/{qrToken}/orders accepts the following body. Send an Idempotency-Key UUID per checkout and reuse it on retry. The response includes orderNumber and trackingToken. The optional X-Visit-Session UUID on signup and placement selects an HttpOnly cookie bound to the QR path. Omit both for anonymous orders.

```json
{"items":[{"menuItemId":"00000000-0000-0000-0000-000000000001","quantity":2,"notes":"No onions"}],"instructions":"Sesame allergy"}
```

Limits are 30 portions, 10 per unique dish and 500 characters per note. Placement allows 6 attempts per IP and 8 per QR per minute, with 10 accepted orders per table per 10 minutes. Invalid links return 404. Excess request rates return 429.

Under /api/public/orders/{trackingToken} use GET for tracking, POST /cancel while Placed, POST /feedback with rating 1 to 5 and optional comment, GET /review-invitation and POST /review-invitation/click. A missing review configuration returns a null URL. Feedback requires Served or Completed. A duplicate rating returns 409.

Owner, manager and staff JWTs permit GET /api/orders?active=false&page=1 with optional status, date (UTC) and table (GUID), GET /api/orders/tables, GET /api/orders/{id}, PATCH /api/orders/{id}/status with status and optional reason, and GET /api/feedback?page=1&rating=2. Pages contain up to 50 rows. Active defaults to true. Advance Placed -> Accepted -> Preparing -> Ready -> Served -> Completed. Staff can cancel before service with a reason. The owner edits googleReviewUrl via PUT /api/restaurants/current/profile.

Connect to /hubs/orders with the staff JWT or anonymously invoke Track(trackingToken). Listen for NewOrderPlaced, OrderStatusChanged and OrderCancelled.
