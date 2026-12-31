import PropTypes from 'prop-types';
import React, { Component } from 'react';
import { connect } from 'react-redux';
import { createSelector } from 'reselect';
import { fetchSeries } from 'Store/Actions/seriesActions';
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

  componentDidMount() {
    this.props.fetchSeries();
  }

  render() {
    return (
      <SeriesIndex
        {...this.props}
      />
    );
  }
}

SeriesIndexConnector.propTypes = {
  fetchSeries: PropTypes.func.isRequired
};

export default connect(createMapStateToProps, mapDispatchToProps)(SeriesIndexConnector);
