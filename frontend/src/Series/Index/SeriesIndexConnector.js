import PropTypes from 'prop-types';
import React, { Component } from 'react';
import { connect } from 'react-redux';
import { createSelector } from 'reselect';
import { fetchSeries } from 'Store/Actions/seriesActions';
import createAjaxRequest from 'Utilities/createAjaxRequest';
import SeriesIndex from './SeriesIndex';

function createMapStateToProps() {
  return createSelector(
    (state) => state.series,
    (series) => {
      return {
        isFetching: series.isFetching,
        isPopulated: series.isPopulated,
        error: series.error,
        items: series.items
      };
    }
  );
}

const mapDispatchToProps = {
  fetchSeries
};

class SeriesIndexConnector extends Component {

  constructor(props, context) {
    super(props, context);

    this.state = {
      searchingSeriesIds: []
    };
  }

  componentDidMount() {
    this.props.fetchSeries();
  }

  onSearchSeriesPress = (seriesId) => {
    this.setState((state) => ({
      searchingSeriesIds: [...state.searchingSeriesIds, seriesId]
    }));

    var ajax = createAjaxRequest({
      url: `/api/v1/series/${seriesId}/search`,
      method: 'POST',
      dataType: 'json'
    });

    ajax.request.done(() => {
      this.setState((state) => ({
        searchingSeriesIds: state.searchingSeriesIds.filter((id) => id !== seriesId)
      }));

      this.props.fetchSeries();
    });

    ajax.request.fail(() => {
      this.setState((state) => ({
        searchingSeriesIds: state.searchingSeriesIds.filter((id) => id !== seriesId)
      }));
    });
  };

  render() {
    return (
      <SeriesIndex
        {...this.props}
        searchingSeriesIds={this.state.searchingSeriesIds}
        onSearchSeriesPress={this.onSearchSeriesPress}
      />
    );
  }
}

SeriesIndexConnector.propTypes = {
  fetchSeries: PropTypes.func.isRequired
};

export default connect(createMapStateToProps, mapDispatchToProps)(SeriesIndexConnector);
