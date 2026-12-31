import PropTypes from 'prop-types';
import React, { Component } from 'react';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageToolbar from 'Components/Page/Toolbar/PageToolbar';
import Table from 'Components/Table/Table';
import TableBody from 'Components/Table/TableBody';
import translate from 'Utilities/String/translate';
import SeriesIndexRow from './SeriesIndexRow';

const columns = [
  {
    name: 'title',
    label: 'Series',
    isVisible: true
  },
  {
    name: 'workCount',
    label: 'Books',
    isVisible: true
  }
];

class SeriesIndex extends Component {

  render() {
    const {
      isFetching,
      isPopulated,
      items,
      error
    } = this.props;

    return (
      <PageContent title={translate('Series')}>
        <PageToolbar />
        <PageContentBody>
          {
            isFetching && !isPopulated &&
              <LoadingIndicator />
          }

          {
            !isFetching && !!error &&
              <div>
                {translate('UnableToLoadSeries')}
              </div>
          }

          {
            isPopulated && !error && !items.length &&
              <div>
                {translate('NoSeriesFound')}
              </div>
          }

          {
            isPopulated && !error && !!items.length &&
              <Table
                columns={columns}
              >
                <TableBody>
                  {
                    items.map((item) => {
                      return (
                        <SeriesIndexRow
                          key={item.id}
                          {...item}
                        />
                      );
                    })
                  }
                </TableBody>
              </Table>
          }
        </PageContentBody>
      </PageContent>
    );
  }
}

SeriesIndex.propTypes = {
  isFetching: PropTypes.bool.isRequired,
  isPopulated: PropTypes.bool.isRequired,
  items: PropTypes.arrayOf(PropTypes.object).isRequired,
  error: PropTypes.object
};

export default SeriesIndex;
