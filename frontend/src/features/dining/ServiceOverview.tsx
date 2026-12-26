import { Link } from 'react-router-dom';
import { useBoard, total, tableStatus } from './dining';
import { money } from '../orders/orderClient';

export function ServiceOverview() {
  const { data: board, isError, refetch } = useBoard();
  if (!board) return isError ? (
    <p role="alert">Could not load tables. <button className="underline" onClick={() => refetch()}>Retry</button></p>
  ) : <p role="status">Loading table service…</p>;

  const { tables, seats, canCash, currency } = board;
  const tickets = seats.flatMap((s) => s.tickets);
  const busy = tickets.filter((t) => ['Placed', 'Accepted', 'Preparing'].includes(t.status)).length;
  const ready = tickets.filter((t) => t.status === 'Ready').length;
  const bills = seats.filter((s) => s.requestedUtc).length;
  const multipleBranches = new Set(tables.map((t) => t.branch)).size > 1;
  return (
    <>
      <header className="service-title">
        <h1>Service overview</h1>
        <Link className="staff-primary" to="/floor">Open table service <span aria-hidden="true">→</span></Link>
      </header>
      {isError && <p role="alert">Connection interrupted. Table status may be out of date.</p>}
      <div className="service-totals">
        <Link to="/floor">Occupied tables<strong>{seats.length}<small> / {tables.length}</small></strong></Link>
        <Link to="/orders">In kitchen<strong>{busy}</strong></Link>
        <Link to="/orders">Ready for pickup<strong>{ready}</strong></Link>
        <Link to={canCash ? '/cashier' : '/floor'}>Bills requested<strong>{bills}</strong></Link>
      </div>
      <section className="service-floor">
        <div className="service-title">
          <h2>Dining tables</h2>
          <span>{tables.length - seats.length} available</span>
        </div>
        {!tables.length && <p>No active tables. Ask a manager to add a table.</p>}
        <div className="service-map">
          {tables.map((table) => {
            const seat = seats.find((s) => s.tableId === table.id);
            const status = tableStatus(seat);
            return (
              <Link key={table.id} to={(seat?.requestedUtc && canCash ? '/cashier' : '/floor') + '?table=' + table.id}>
                <strong>{table.label}</strong>
                {multipleBranches && <small>{table.branch}</small>}
                <span className="table-state" data-state={status}>{status}</span>
                {seat && <small>{money(total(seat), currency)}</small>}
              </Link>
            );
          })}
        </div>
      </section>
    </>
  );
}
