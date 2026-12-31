import PropTypes from 'prop-types';
import React from 'react';
import TableRow from 'Components/Table/TableRow';
import TableRowCell from 'Components/Table/Cells/TableRowCell';

function SeriesIndexRow(props) {
  const {
    title,
    workCount
  } = props;

  return (
    <TableRow>
      <TableRowCell>
        {title}
      </TableRowCell>
      <TableRowCell>
        {workCount}
      </TableRowCell>
    </TableRow>
  );
}

SeriesIndexRow.propTypes = {
  id: PropTypes.number.isRequired,
  title: PropTypes.string.isRequired,
  workCount: PropTypes.number
};

export default SeriesIndexRow;
