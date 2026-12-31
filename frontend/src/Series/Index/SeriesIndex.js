import PropTypes from 'prop-types';
import React, { Component } from 'react';
import AuthorPoster from 'Author/AuthorPoster';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import SpinnerButton from 'Components/Link/SpinnerButton';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageToolbar from 'Components/Page/Toolbar/PageToolbar';
import translate from 'Utilities/String/translate';
import styles from './SeriesIndex.css';

function getFirstCover(links) {
  if (!links || !links.length) {
    return [];
  }

  for (var i = 0; i < links.length; i++) {
    if (links[i].images && links[i].images.length) {
      return links[i].images;
    }
  }

  return [];
}

class SeriesIndex extends Component {

  render() {
    const {
      isFetching,
      isPopulated,
      items,
      error,
      searchingSeriesIds,
      onSearchSeriesPress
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
              <div className={styles.grid}>
                {
                  items.map((item) => {
                    var images = getFirstCover(item.links);
                    var isSearching = searchingSeriesIds.includes(item.id);

                    return (
                      <div
                        key={item.id}
                        className={styles.card}
                      >
                        <div className={styles.posterContainer}>
                          {
                            images.length > 0 ?
                              <AuthorPoster
                                className={styles.poster}
                                images={images}
                                coverType={'cover'}
                                size={250}
                                lazy={false}
                                overflow={true}
                              /> :
                              <div className={styles.noPoster}>
                                {item.title}
                              </div>
                          }
                        </div>

                        <div className={styles.info}>
                          <div className={styles.title}>
                            {item.title}
                          </div>
                          <div className={styles.bookCount}>
                            {item.links ? item.links.length : item.workCount} {item.links && item.links.length === 1 ? 'book' : 'books'}
                          </div>
                        </div>

                        <div className={styles.actions}>
                          <SpinnerButton
                            className={styles.searchButton}
                            isSpinning={isSearching}
                            onPress={() => onSearchSeriesPress(item.id)}
                          >
                            Search & Monitor All
                          </SpinnerButton>
                        </div>
                      </div>
                    );
                  })
                }
              </div>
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
  error: PropTypes.object,
  searchingSeriesIds: PropTypes.arrayOf(PropTypes.number).isRequired,
  onSearchSeriesPress: PropTypes.func.isRequired
};

export default SeriesIndex;
