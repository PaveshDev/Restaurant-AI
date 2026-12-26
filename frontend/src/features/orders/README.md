# Table ordering

Both menu views use AddDish and CartLink. Checkout persists quantities, notes and a retry key per QR token in session storage. The API calculates final prices. A placement retry reuses the key until the cart changes.

The tracking page subscribes to one order. The staff board listens for tenant events and displays a visual new-ticket alert. TanStack Query refreshes on events and polls every five seconds when disconnected. The browser can reconnect without losing the tracking link.

Private feedback and Google reviews are separate actions. The Google link appears for every served or completed order when the owner has configured a valid link.
